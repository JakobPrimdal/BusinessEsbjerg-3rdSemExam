using Infrastructure;
using System.Globalization;
using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using LinqToDB;
using Service.DTOs;
using Service.Exceptions;
using Service.Interfaces;

namespace Service;

public class HolidayService(HolidayDb db, TimeProvider clock, IActivityLogService activityLog) : IHolidayService {
    public const string EarnedType = "earned";     // + holiday earned in a month (the monthly job)
    private const string UsageType = "usage";       // - holiday taken: written when a request is approved
    private const string ReversalType = "reversal"; // + undoes a usage line (cancelled approved holiday, later)
    private const string ExpiredType = "expired";
    public const string AdjustmentType = "adjustment"; // work schedule changed: remaining days converted to the new daily hours
    public const string Weeks1To5 = "weeks_1_5";
    public const string Week6 = "week_6";
    public const int ExpiryWarningMonths = 3;
    
    // Notice periods for holiday requests
    public const string NoticeMainHolidayMonthsKey = "notice_main_holiday_months";
    public const string NoticeOtherHolidayMonthsKey = "notice_other_holiday_months";

    private const decimal FullTimeWeeklyHours = 37m;
    
    private const int HourDecimals = 2;
    private const string EmployeeOnlyError = "Work hours can only be added to employee accounts"; 
    public const string NoRuleSetError = "Der findes intet aktivt regelsæt for perioden";
    public static decimal RoundHours(decimal hours)
        => Math.Round(hours, HourDecimals, MidpointRounding.AwayFromZero);

    // triggeredBy = the admin's user id when started manually, null when started by the scheduler (logged as "System")
    public int AddMonthlyHolidayForAll(DateOnly anyDayInMonth, string? triggeredBy = null)
    {
        var month = FirstDayOfMonth(anyDayInMonth);
        var lastDay = month.AddMonths(1).AddDays(-1);

        var userIds = (from w in db.WorkHours
            join u in db.Users on w.UserId equals u.UserId
            where w.ValidFrom <= lastDay && w.IsActive && u.Role == UserRole.User
            select w.UserId)
            .Distinct()
            .ToList();

        var added = 0;
        foreach (var userId in userIds)
            if (AddMonthlyHoliday(userId, month))
                added++;

        if (added > 0)
            activityLog.Log(triggeredBy, ActivityLogActions.MonthlyHolidayAdded, $"Ferie for {month:MM.yyyy} tilføjet for {added} medarbejder(e)");
        
        return added;
    }

    public bool AddMonthlyHoliday(string userId, DateOnly anyDayInMonth)
    {
        var month = FirstDayOfMonth(anyDayInMonth);

        var ruleSet = FindRuleSet(month) ?? throw new BadRequestException(NoRuleSetError);
        var earning = CalculateMonth(userId, month, ruleSet);

        if (earning is null)
            return false;

        var addedWeeks1To5 = AddEarned(
            userId,
            month,
            Weeks1To5,
            earning.WeeklyHours,
            ruleSet,
            earning.Weeks1To5Hours);

        var addedWeek6 = false;

        if (ruleSet.Week6EarningRate > 0)
        {
            addedWeek6 = AddEarned(
                userId,
                month,
                Week6,
                earning.WeeklyHours,
                ruleSet,
                earning.Week6Hours);
        }

        return addedWeeks1To5 || addedWeek6;
    }
    
    // 'leaveOut' is a saved request that must not be counted, because it is the one being checked
    // (the accountant approving a pending request: it is added as 'notSavedYet' instead).
    public decimal ProjectedBalance(string userId, string holidayType, DateOnly date,
        PlannedUse? notSavedYet = null, Guid? leaveOut = null)
    {
        var earned = EarnedLots(userId, holidayType, date);

        // Approved holiday comes from the ledger (usage lines), pending holiday from the requests.
        // A request is in one of the two, never both, so nothing is counted twice.
        var planned = ApprovedUses(userId, holidayType);
        planned.AddRange(db.HolidayRequests
            .Where(r => r.UserId == userId
                        && r.HolidayType == holidayType
                        && r.Status == HolidayRequestStatus.Pending
                        && r.StartDate < date)
            .Select(r => new { r.Id, r.StartDate, r.Hours })
            .ToList()
            .Where(r => r.Id != leaveOut)
            .Select(r => new PlannedUse(r.StartDate, r.Hours)));
        if (notSavedYet != null)
            planned.Add(notSavedYet);

        return CalculateBalance(earned, planned, date);
    }

    public void RecordUsage(HolidayRequest request, string decidedBy)
    {
        // Lots up to 14 months ahead, to find the account that pays back debt
        // (week 6: the next 1 May; weeks 1-5: the next month)
        var earned = EarnedLots(request.UserId, request.HolidayType, request.StartDate.AddMonths(14));

        var ruleSet = FindRuleSet(request.StartDate) ?? throw new BadRequestException(NoRuleSetError);
        
        var debtAccount = earned
          .Where(l => l.UsableFrom > request.StartDate)
          .OrderBy(l => l.UsableFrom)
          .Select(l => (DateOnly?)l.AccountStart)
          .FirstOrDefault()
           ?? NewAccountFor(request.HolidayType, request.UserId, request.StartDate, ruleSet).EarningStart;
        
        var parts = AllocateUse(earned, ApprovedUses(request.UserId, request.HolidayType),
            new PlannedUse(request.StartDate, request.Hours), debtAccount);

        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var part in parts)
        {
            var account = GetOrCreateAccount(request.UserId, request.HolidayType, part.AccountStart, ruleSet);
            
            db.Insert(new HolidayTransaction
            {
                Id = Guid.NewGuid(),
                HolidayAccountId = account.Id,
                UserId = request.UserId,
                Type = UsageType,
                Hours = -part.Hours,
                TransactionDate = request.StartDate,
                PeriodMonth = null,
                Reason = $"Holiday {request.StartDate:yyyy-MM-dd} - {request.EndDate:yyyy-MM-dd}",
                CreatedBy = decidedBy,
                HolidayRequestId = request.Id,
                CreatedAt = now
            });
        }
    }
    
    // gives back the hours of an approved request when its cancellation is approved
    public decimal RecordReversal(HolidayRequest request, string decidedBy)
    {
        var lines = db.HolidayTransactions
            .Where(t => t.HolidayRequestId == request.Id && (t.Type == UsageType || t.Type == ReversalType))
            .ToList();

        var now = clock.GetUtcNow().UtcDateTime;
        decimal returned = 0;
        foreach (var perAccount in lines.GroupBy(t => t.HolidayAccountId))
        {
            // what is still used on this account (a usage line is negative)
            var stillUsed = -perAccount.Sum(t => t.Hours);
            if (stillUsed <= 0)
                continue;

            db.Insert(new HolidayTransaction
            {
                Id = Guid.NewGuid(),
                HolidayAccountId = perAccount.Key,
                UserId = request.UserId,
                Type = ReversalType,
                Hours = stillUsed,
                TransactionDate = request.StartDate,
                PeriodMonth = null,
                Reason = $"Cancelled holiday {request.StartDate:yyyy-MM-dd} - {request.EndDate:yyyy-MM-dd}",
                CreatedBy = decidedBy,
                HolidayRequestId = request.Id,
                CreatedAt = now
            });
            returned += stillUsed;
        }
        return RoundHours(returned);
    }

    private List<PlannedUse> ApprovedUses(string userId, string holidayType)
    {
        var uses = (from t in db.HolidayTransactions 
            join a in db.HolidayAccounts on t.HolidayAccountId equals a.Id
            where t.UserId == userId
                  && a.HolidayType == holidayType
                  && (t.Type == UsageType || t.Type == ReversalType)
                  && t.HolidayRequestId != null
            select new { RequestId = t.HolidayRequestId!.Value, t.TransactionDate, t.Hours })
            .ToList()
            .GroupBy(t => t.RequestId)
            .Select(g => new PlannedUse(g.Min(t => t.TransactionDate), -g.Sum(t => t.Hours)))
            .Where(p => p.Hours > 0)
            .ToList();

        uses.AddRange(AdjustmentLines(userId, holidayType)
            .Where(a => a.Hours < 0)
            .Select(a => new PlannedUse(a.Date, -a.Hours)));

        // Approved transfers deduct hours from the account
        var transferOuts =
            (from t in db.HolidayTransactions
                join a in db.HolidayAccounts
                    on t.HolidayAccountId equals a.Id
                where t.UserId == userId
                      && t.Type == "transfer_out"
                      && a.HolidayType == holidayType
                      && t.Hours < 0
                select new
                {
                    t.TransactionDate,
                    t.Hours
                })
            .ToList();

        uses.AddRange(transferOuts.Select(t =>
            new PlannedUse(t.TransactionDate, -t.Hours)));

        return uses;
    }
    
    public decimal EarnedHoursForMonth(string userId, string holidayType, DateOnly anyDayInMonth)
    {
        var month = FirstDayOfMonth(anyDayInMonth);
        return SavedAccruals(userId, holidayType).TryGetValue(month, out var saved)
            ? saved
            : CalculatedHoursForMonth(userId, holidayType, month);
    }

    // One lot per month the employee has worked, for months whose holiday is usable on or before 'date'
    private List<EarnedLot> EarnedLots(
        string userId,
        string holidayType,
        DateOnly date)
    {
        var firstSchedule = db.WorkHours
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.ValidFrom)
            .ThenBy(w => w.CreatedAt)
            .FirstOrDefault();

        if (firstSchedule is null)
            return [];

        var saved = SavedAccruals(userId, holidayType);
        var lots = new List<EarnedLot>();

        for (var month = FirstDayOfMonth(firstSchedule.ValidFrom);
             month <= PreviousMonth(date);
             month = month.AddMonths(1))
        {
            var ruleSet = FindRuleSet(month);

            if (ruleSet is null)
                continue;

            var account = NewAccountFor(
                holidayType,
                userId,
                month,
                ruleSet);

            var monthOver = month.AddMonths(1);

            var usableFrom = monthOver > account.UsageStart
                ? monthOver
                : account.UsageStart;

            if (usableFrom > date)
                continue;

            var hours = saved.TryGetValue(month, out var savedHours)
                ? savedHours
                : CalculatedHoursForMonth(userId, holidayType, month);

            if (hours > 0)
            {
                lots.Add(new EarnedLot(
                    usableFrom,
                    account.UsageEnd,
                    hours,
                    account.EarningStart));
            }
        }
        
        foreach (var a in AdjustmentLines(userId, holidayType).Where(a => a.Hours > 0 && a.Date <= date))
        {
            lots.Add(new EarnedLot(
                a.Date,
                a.UsageEnd,
                a.Hours,
                a.AccountStart));
        }

        // Include potential hours transferred from a previous holiday period
        var transferredHours =
            (from t in db.HolidayTransactions
                join a in db.HolidayAccounts
                    on t.HolidayAccountId equals a.Id
                where t.UserId == userId
                      && t.Type == "transfer_in"
                      && a.HolidayType == holidayType
                      && t.Hours > 0
                      && t.TransactionDate <= date
                select new
                {
                    t.Hours,
                    t.TransactionDate,
                    a.EarningStart,
                    a.UsageStart,
                    a.UsageEnd
                })
            .ToList();

        foreach (var transfer in transferredHours)
        {
            var usableFrom = transfer.TransactionDate > transfer.UsageStart
                ? transfer.TransactionDate
                : transfer.UsageStart;

            if (usableFrom <= date && transfer.UsageEnd >= usableFrom)
                lots.Add(new EarnedLot(usableFrom, transfer.UsageEnd, transfer.Hours, transfer.EarningStart, true));
        }

        return lots;

    }

    private Dictionary<DateOnly, decimal> SavedAccruals(string userId, string holidayType)
        => (from t in db.HolidayTransactions
            join a in db.HolidayAccounts on t.HolidayAccountId equals a.Id
            where t.UserId == userId
                  && t.Type == EarnedType
                  && t.PeriodMonth != null
                  && a.HolidayType == holidayType
            select new { Month = t.PeriodMonth!.Value, t.Hours })
            .ToList()
            .GroupBy(x => x.Month)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Hours));

    private decimal CalculatedHoursForMonth(
        string userId,
        string holidayType,
        DateOnly month)
    {
        var ruleSet = FindRuleSet(month);

        if (ruleSet is null)
            return 0;

        var earning = CalculateMonth(userId, month, ruleSet);

        if (earning is null)
            return 0;

        return holidayType == Week6
            ? earning.Week6Hours
            : earning.Weeks1To5Hours;
    }
    
     public int ExpireUnusedHoliday(DateOnly today)
    {
        var endedAccounts = db.HolidayAccounts
            .Where(a => a.Status == HolidayAccountStatus.Open && a.UsageEnd < today)
            .ToList()
            .Where(a =>
            {
                // A pending transfer request must be decided before the remaining balance can be expired.
                var hasPendingTransfer = db.HolidayTransferRequests.Any(r => r.SourceHolidayAccountId == a.Id && r.Status == HolidayTransferRequestStatus.Pending);

                if (hasPendingTransfer)
                    return false;

                // Both week 5 and week 6 must remain open until their transfer deadline.
                var ruleValidFrom = db.HolidayTransactions
                    .Where(t =>
                        t.HolidayAccountId == a.Id &&
                        t.Type == EarnedType &&
                        t.RuleValidFrom != null)
                    .OrderBy(t => t.PeriodMonth)
                    .Select(t => t.RuleValidFrom)
                    .FirstOrDefault();

                var ruleSet = ruleValidFrom == null
                    ? null
                    : db.HolidayRuleSets.FirstOrDefault(r => r.ValidFrom == ruleValidFrom.Value);

                if (ruleSet?.HolidayTransferEnabled == true && a.TransferDeadline >= today)
                    return false;

                return true;
            })
            .ToList();

        foreach (var account in endedAccounts)
        {
            var hoursLeft = db.HolidayTransactions
                .Where(t => t.HolidayAccountId == account.Id)
                .Select(t => t.Hours)
                .ToList()
                .Sum();
            
            using var transaction = db.BeginTransaction();

            if (hoursLeft > 0)
            {
                db.Insert(new HolidayTransaction
                {
                    Id = Guid.NewGuid(),
                    HolidayAccountId = account.Id,
                    UserId = account.UserId,
                    Type = ExpiredType,
                    Hours = -hoursLeft,
                    TransactionDate = account.UsageEnd,
                    Reason = $"Expired {account.UsageEnd:yyyy-MM-dd}",
                    CreatedAt = clock.GetUtcNow().UtcDateTime
                });

                activityLog.Log(null, ActivityLogActions.HolidayExpired, $"{hoursLeft:0.##} timer udløbet for {UsernameOf(account.UserId)} ({account.UsageStart:dd.MM.yyyy}-{account.UsageEnd:dd.MM.yyyy})");
            }

            db.HolidayAccounts
                .Where(a => a.Id == account.Id)
                .Set(a => a.Status, HolidayAccountStatus.Closed)
                .Update();

            transaction.Commit();
        }

        return endedAccounts.Count;
    }
    
    public List<ExpiredHolidayDTO> GetExpiredHoliday()
        => (from t in db.HolidayTransactions
            join a in db.HolidayAccounts on t.HolidayAccountId equals a.Id
            join u in db.Users on t.UserId equals u.UserId
            where t.Type == ExpiredType
            orderby t.TransactionDate descending
            select new { u.Username, a.HolidayType, a.UsageStart, a.UsageEnd, t.Hours })
            .ToList()
            .Select(x => new ExpiredHolidayDTO(x.Username, x.HolidayType, x.UsageStart, x.UsageEnd, -x.Hours))
            .ToList();

    // Holiday "expires soon" when the account is open, still has hours and must be used within ExpiryWarningMonths.
    // Both the accountant's list and the employee's own balance use this rule, so they always agree.
    public static bool ExpiresSoon(string status, DateOnly usageEnd, decimal hoursLeft, DateOnly today)
        => status == HolidayAccountStatus.Open && hoursLeft > 0 && usageEnd >= today && usageEnd <= today.AddMonths(ExpiryWarningMonths);

    // Hours left on one account today. Adjustment lines dated in the future (a later schedule change) do not count yet.
    private static decimal HoursLeft(IEnumerable<HolidayTransaction> lines, DateOnly today)
        => lines.Where(t => t.Type != AdjustmentType || t.TransactionDate <= today).Sum(t => t.Hours);

    public List<ExpiringHolidayDTO> GetExpiringHoliday()
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var warnUntil = today.AddMonths(ExpiryWarningMonths);

        // Only fetch the accounts that can match, ExpiresSoon makes the final decision
        var accounts = (from a in db.HolidayAccounts
                join u in db.Users on a.UserId equals u.UserId
                where a.Status == HolidayAccountStatus.Open && a.UsageEnd >= today && a.UsageEnd <= warnUntil
                select new { a.Id, a.Status, u.Username, a.HolidayType, a.UsageEnd })
            .ToList();

        var result = new List<ExpiringHolidayDTO>();
        foreach (var account in accounts)
        {
            var hoursLeft = HoursLeft(db.HolidayTransactions.Where(t => t.HolidayAccountId == account.Id).ToList(), today);

            if (ExpiresSoon(account.Status, account.UsageEnd, hoursLeft, today))
            {
                var daysLeft = account.UsageEnd.DayNumber - today.DayNumber;
                result.Add(new ExpiringHolidayDTO(account.Username, account.HolidayType, account.UsageEnd, hoursLeft, daysLeft));
            }
        }

        return result.OrderBy(r => r.Deadline).ToList(); // the nearest deadline first
    }

    // One row per employee with both ledgers for one holiday year.
    // The year is the year the earning starts: 2025 = weeks 1-5 earned from 1 September 2025 and the 6th week earned in 2025.
    // Without a year the current holiday year is used.
    public BalanceOverviewDTO GetBalanceOverview(int? year = null)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var chosen = year ?? HolidayYearStart(today).Year;

        var years = db.HolidayAccounts
            .Select(a => a.EarningStart)
            .Distinct()
            .ToList()
            .Select(d => d.Year)
            .Append(chosen)
            .Distinct()
            .OrderByDescending(y => y)
            .ToList();

        var firstDay = new DateOnly(chosen, 1, 1);
        var lastDay = new DateOnly(chosen, 12, 31);
        var accounts = db.HolidayAccounts
            .Where(a => a.EarningStart >= firstDay && a.EarningStart <= lastDay)
            .ToList();

        var accountIds = accounts.Select(a => a.Id).ToList();
        var lines = db.HolidayTransactions
            .Where(t => accountIds.Contains(t.HolidayAccountId))
            .ToList();

        HolidayLedgerDTO Ledger(string userId, string holidayType)
        {
            var ids = accounts.Where(a => a.UserId == userId && a.HolidayType == holidayType).Select(a => a.Id).ToList();
            var mine = lines.Where(t => ids.Contains(t.HolidayAccountId)).ToList();
            return new HolidayLedgerDTO(
                EarnedHours: mine.Where(t => t.Type == EarnedType).Sum(t => t.Hours),
                HoursLeft: HoursLeft(mine, today));
        }

        var employees = db.Users
            .Where(u => u.Role == UserRole.User)
            .OrderBy(u => u.Username)
            .ToList()
            .Select(u => new EmployeeBalanceDTO(
                u.UserId, u.Username, u.IsActive,
                Ledger(u.UserId, Weeks1To5),
                Ledger(u.UserId, Week6)))
            .ToList();

        return new BalanceOverviewDTO(chosen, years, employees);
    }

    public HolidayBalanceDTO GetBalance(string userId)
    {
        EnsureUserExists(userId);
        var accounts = db.HolidayAccounts
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.HolidayType)
            .ThenByDescending(a => a.EarningStart)
            .ToList();

        var transactions = db.HolidayTransactions
            .Where(t => t.UserId == userId)
            .ToList();
        
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        
        var accountDtos = accounts.Select(a =>
        {
            var mine = transactions.Where(t => t.HolidayAccountId == a.Id).ToList();
            var months = mine
                .Where(t => t.Type == EarnedType && t.PeriodMonth != null)
                .OrderBy(t => t.PeriodMonth)
                .Select(t => new MonthlyHolidayDTO(t.PeriodMonth!.Value, t.Hours, t.WeeklyHoursUsed))
                .ToList();

            var hoursLeft = HoursLeft(mine, today);

            return new HolidayAccountDTO(
                a.Id, a.HolidayType,
                a.EarningStart, a.EarningEnd, a.UsageStart, a.UsageEnd, a.TransferDeadline,
                a.Status,
                BalanceHours: hoursLeft,
                Months: months,
                DaysUntilExpiry: a.UsageEnd.DayNumber - today.DayNumber,
                ExpiresSoon: ExpiresSoon(a.Status, a.UsageEnd, hoursLeft, today));
        }).ToList();

        decimal Open(string type) =>
            accountDtos.Where(a => a.HolidayType == type && a.Status == HolidayAccountStatus.Open).Sum(a => a.BalanceHours);

        return new HolidayBalanceDTO(userId, Open(Weeks1To5), Open(Week6), accountDtos);
    }

    public WorkHour ChangeWorkHours(CreateWorkHourDTO dto, string? createdBy = null)
    {
        if (string.IsNullOrWhiteSpace(dto.UserId))
            throw new BadRequestException("UserId is required");

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var hasHistory = db.WorkHours.Any(w => w.UserId == dto.UserId);

        if (hasHistory && dto.ValidFrom < today)
            throw new BadRequestException("The change can only be valid from today or later");

        if (hasHistory && dto.ValidFrom.DayOfWeek != DayOfWeek.Monday)
            throw new BadRequestException("A schedule change must start on a monday");
        
        if (db.WorkHours.Any(w => w.UserId == dto.UserId && w.ValidFrom > dto.ValidFrom && w.IsActive))
            throw new BadRequestException("A later schedule already exists for this employee");
        
        if (db.HolidayRequests.Any(r => r.UserId == dto.UserId && (r.Status == HolidayRequestStatus.Pending || r.Status == HolidayRequestStatus.CancellationRequested)))
            throw new BadRequestException("The employee has undecided holiday requests that must be decided first");
        
        if (db.WorkHours.Any(w => w.UserId == dto.UserId && w.ValidFrom == dto.ValidFrom && w.IsActive))
            throw new BadRequestException("An employee cannot have two work schedules with the same valid from date");
        
        EnsureUserExists(dto.UserId);

        if (!db.Users.Any(u => u.UserId == dto.UserId && u.Role == UserRole.User))
            throw new BadRequestException(EmployeeOnlyError);

        var mon = ParseDay(dto.Mon, "Monday");
        var tue = ParseDay(dto.Tue, "Tuesday");
        var wed = ParseDay(dto.Wed, "Wednesday");
        var thu = ParseDay(dto.Thu, "Thursday");
        var fri = ParseDay(dto.Fri, "Friday");

        // The schedule that applies until the new one starts
        var previous = db.WorkHours
            .Where(w => w.UserId == dto.UserId && w.ValidFrom <= dto.ValidFrom && w.IsActive)
            .OrderByDescending(w => w.ValidFrom)
            .ThenByDescending(w => w.CreatedAt)
            .ToList()
            // Skip deactivated users
            .FirstOrDefault(w => WeeklyHours(w) > 0);

        var workHour = new WorkHour
        {
            Id = Guid.NewGuid(),
            UserId = dto.UserId,
            ValidFrom = dto.ValidFrom,
            MonStart = mon.Start, MonEnd = mon.End,
            TueStart = tue.Start, TueEnd = tue.End,
            WedStart = wed.Start, WedEnd = wed.End,
            ThuStart = thu.Start, ThuEnd = thu.End,
            FriStart = fri.Start, FriEnd = fri.End,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        
        if (WeeklyHours(workHour) == 0)
            throw new BadRequestException("A schedule needs at least one working day");
        
        using var transaction = db.BeginTransaction();
        db.Insert(workHour);
        if (previous is not null)
            ConvertBalances(previous, workHour, createdBy);

        activityLog.Log(createdBy, ActivityLogActions.WorkHoursAdded, $"Arbejdstid for {UsernameOf(dto.UserId)} fra {dto.ValidFrom:dd.MM.yyyy}: {WeeklyHours(workHour):0.##} timer/uge");
        transaction.Commit();

        return workHour;
    }
    
    public WorkHour ToggleWorkSchedule(Guid id, string adminId)
    {
        var schedule = db.WorkHours.FirstOrDefault(w => w.Id == id) ?? throw new NotFoundException("The given work schedule was not found");

        if (!schedule.IsActive && db.WorkHours.Any(w =>
                w.Id != id &&
                w.UserId == schedule.UserId &&
                w.ValidFrom == schedule.ValidFrom &&
                w.IsActive))
            throw new BadRequestException("The employee already has an active work schedule with this valid from date");

        using var transaction = db.BeginTransaction();

        var newStatus = !schedule.IsActive;

        db.WorkHours
            .Where(w => w.Id == id)
            .Set(w => w.IsActive, newStatus)
            .Update();

        activityLog.Log(
            adminId,
            ActivityLogActions.WorkHoursToggled,    
            $"{(newStatus ? "Aktiverede" : "Deaktiverede")} arbejdstid for {UsernameOf(schedule.UserId)} fra {schedule.ValidFrom:dd.MM.yyyy}");

        transaction.Commit();

        schedule.IsActive = newStatus;

        return schedule;
    }

    public static decimal AverageDayHours(WorkHour w)
    {
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday }
            .Count(d => w.HoursOn(d) > 0);
        return days == 0 ? 0 : WeeklyHours(w) / days;
    }

    private void ConvertBalances(WorkHour oldSchedule, WorkHour newSchedule, string? createdBy)
    {
        var oldDay = AverageDayHours(oldSchedule);
        var newDay = AverageDayHours(newSchedule);
        if (oldDay == 0 || newDay == 0 || oldDay == newDay)
            return;

        var now = clock.GetUtcNow().UtcDateTime;
        var accounts = db.HolidayAccounts
            .Where(a => a.UserId == newSchedule.UserId && a.Status == HolidayAccountStatus.Open && a.UsageEnd >= newSchedule.ValidFrom)
            .ToList();

        foreach (var account in accounts)
        {
            var balance = db.HolidayTransactions
                .Where(t => t.HolidayAccountId == account.Id)
                .Select(t => t.Hours)
                .ToList()
                .Sum();

            var newBalance = RoundHours(balance * newDay / oldDay);
            var change = newBalance - balance;
            if (change == 0)
                continue;

            InsertAdjustment(account, newSchedule, change, 
          $"Work schedule changed {newSchedule.ValidFrom:yyyy-MM-dd}: " + $"{balance:0.##} h = {RoundHours(balance / oldDay):0.##} days, now {newBalance:0.##} h", createdBy);
        }
    }
    
    
    private void InsertAdjustment(HolidayAccount account, WorkHour newSchedule, decimal hours, string reason, string? createdBy)
    {
        db.Insert(new HolidayTransaction
        {
            Id = Guid.NewGuid(),
            HolidayAccountId = account.Id,
            UserId = newSchedule.UserId,
            Type = AdjustmentType,
            Hours = hours,
            TransactionDate = newSchedule.ValidFrom,
            WeeklyHoursUsed = WeeklyHours(newSchedule),
            Reason = reason,
            CreatedBy = createdBy,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        });
    }

    // A schedule change converts the balance when it is saved
    private void ConvertNewAccrual(HolidayAccount account, string userId, DateOnly month, decimal hours)
    {
        var monthEnd = month.AddMonths(1).AddDays(-1);
        var schedules = db.WorkHours
            .Where(w => w.UserId == userId && w.IsActive)
            .OrderBy(w => w.ValidFrom)
            .ThenBy(w => w.CreatedAt)
            .ToList();

        var current = hours;
        WorkHour? previous = null;
        foreach (var schedule in schedules)
        {
            // Only changes that start after this month, on an account that is still in use then
            if (previous is not null && schedule.ValidFrom > monthEnd && account.UsageEnd >= schedule.ValidFrom)
            {
                var oldDay = AverageDayHours(previous);
                var newDay = AverageDayHours(schedule);
                if (oldDay > 0 && newDay > 0 && oldDay != newDay)
                {
                    var converted = RoundHours(current * newDay / oldDay);
                    if (converted != current)
                        InsertAdjustment(account, schedule, converted - current,
                            $"Work schedule changed {schedule.ValidFrom:yyyy-MM-dd}: holiday earned for {month:yyyy-MM} " +
                            $"{current:0.##} h -> {converted:0.##} h", null);
                    current = converted;
                }
            }

            if (WeeklyHours(schedule) > 0)
                previous = schedule;
        }
    }

    private record Adjustment(DateOnly Date, decimal Hours, DateOnly AccountStart, DateOnly UsageEnd);

    private List<Adjustment> AdjustmentLines(string userId, string holidayType)
        => (from t in db.HolidayTransactions
            join a in db.HolidayAccounts on t.HolidayAccountId equals a.Id
            where t.UserId == userId && t.Type == AdjustmentType && a.HolidayType == holidayType
            select new { Date = t.TransactionDate, t.Hours, a.EarningStart, a.UsageStart, a.UsageEnd })
            .ToList()
            // Hours that are not usable yet (week 6 before its usage period) count from the usage start
            .Select(x => new Adjustment(x.Date > x.UsageStart ? x.Date : x.UsageStart, x.Hours, x.EarningStart, x.UsageEnd))
            .ToList();
        
    private static (string? Start, string? End) ParseDay(WorkDayDTO? day, string dayName)
    {
        var startText = day?.Start;
        var endText = day?.End;
        
        if (string.IsNullOrWhiteSpace(startText) && string.IsNullOrWhiteSpace(endText))
            return (null, null);
        
        if (string.IsNullOrWhiteSpace(startText) || string.IsNullOrWhiteSpace(endText))
            throw new BadRequestException(dayName + ": both start and end time are required");
        
        if (!TimeOnly.TryParseExact(startText, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
            || !TimeOnly.TryParseExact(endText, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
            throw new BadRequestException(dayName + ": times must be in the format HH:MM");

        if (end <= start)
            throw new BadRequestException(dayName + ": end time must be after start time");
       
        return (start.ToString("HH:mm", CultureInfo.InvariantCulture), end.ToString("HH:mm", CultureInfo.InvariantCulture));
    }
    
    public string UsernameOf(string userId)
        => db.Users.Where(u => u.UserId == userId).Select(u => u.Username).FirstOrDefault() ?? userId;
    
    public static decimal CalculateWeeks1To5Hours(decimal weeklyHours, decimal daysPerMonth)
        => Math.Round(daysPerMonth * weeklyHours / 5m, HourDecimals, MidpointRounding.AwayFromZero);

    public static decimal CalculateWeek6Hours(decimal weeklyHours, decimal fullTimeHoursPerMonth)
        => Math.Round(fullTimeHoursPerMonth * weeklyHours / FullTimeWeeklyHours, HourDecimals, MidpointRounding.AwayFromZero);

    public static decimal WeeklyHours(WorkHour w)
        => RoundHours(
            w.HoursOn(DayOfWeek.Monday) + w.HoursOn(DayOfWeek.Tuesday) + w.HoursOn(DayOfWeek.Wednesday) +
            w.HoursOn(DayOfWeek.Thursday) + w.HoursOn(DayOfWeek.Friday));

    public static DateOnly HolidayYearStart(DateOnly date)
        => new(date.Month >= 9 ? date.Year : date.Year - 1, 9, 1);

    public static DateOnly FirstDayOfMonth(DateOnly date) => new(date.Year, date.Month, 1);
    public static DateOnly PreviousMonth(DateOnly today) => FirstDayOfMonth(today).AddMonths(-1);
    
    public static DateOnly EndOfHolidayYear(DateOnly date)
        => HolidayYearStart(date).AddYears(1).AddDays(-1);
    
    public record EarnedLot(DateOnly UsableFrom, DateOnly UsableTo, decimal Hours, DateOnly AccountStart = default, bool IsTransferred = false);

    // Part of a holiday taken from one account
    public record UsePart(DateOnly AccountStart, decimal Hours);

    // Holiday that is planned (pending or approved) and uses hours from the day it starts
    public record PlannedUse(DateOnly StartDate, decimal Hours);
    
    private sealed class OpenLot(DateOnly usableTo, decimal hours, DateOnly accountStart, bool isTransferred)
    {
        public DateOnly UsableTo { get; } = usableTo;
        public decimal Hours { get; set; } = hours;
        public DateOnly AccountStart { get; } = accountStart;
        public bool IsTransferred { get; } = isTransferred;
    }
    public static decimal CalculateBalance(
        IEnumerable<EarnedLot> earned, IEnumerable<PlannedUse> planned, DateOnly date)
    {
        var (open, debt) = Simulate(earned, planned, date);
        open.RemoveAll(l => l.UsableTo < date);
        return RoundHours(open.Sum(l => l.Hours) - debt);
    }

    public static List<UsePart> AllocateUse(
        IEnumerable<EarnedLot> earned, IEnumerable<PlannedUse> earlier, PlannedUse use, DateOnly debtAccount)
    {
        var (open, _) = Simulate(earned, earlier, use.StartDate);
        open.RemoveAll(l => l.UsableTo < use.StartDate);

        var parts = new List<UsePart>();
        var needed = use.Hours;
        foreach (var lot in open.OrderBy(l => l.IsTransferred ? 0 : 1).ThenBy(l => l.UsableTo))
        {
            if (needed == 0)
                break;
            var take = Math.Min(needed, lot.Hours);
            if (take > 0)
                parts.Add(new UsePart(lot.AccountStart, take));
            needed -= take;
        }
        if (needed > 0)
            parts.Add(new UsePart(debtAccount, needed));

        // One part per account
        return parts
            .GroupBy(p => p.AccountStart)
            .Select(g => new UsePart(g.Key, RoundHours(g.Sum(p => p.Hours))))
            .ToList();
    }
    
    private static (List<OpenLot> Open, decimal Debt) Simulate(
        IEnumerable<EarnedLot> earned, IEnumerable<PlannedUse> planned, DateOnly date)
    {
        var events = earned
            .Where(l => l.UsableFrom <= date)
            .Select(l => (
                Date: l.UsableFrom,
                Order: l.IsTransferred ? 0 : 1,
                Lot: (EarnedLot?)l,
                Use: (PlannedUse?)null))
            .Concat(planned
                .Where(p => p.StartDate < date)
                .Select(p => (
                    Date: p.StartDate,
                    Order: 2,
                    Lot: (EarnedLot?)null,
                    Use: (PlannedUse?)p)))
            .OrderBy(e => e.Date)
            .ThenBy(e => e.Order);

        var open = new List<OpenLot>();
        decimal debt = 0;

        foreach (var e in events)
        {
            open.RemoveAll(l => l.UsableTo < e.Date); // expired

            if (e.Lot != null)
            {
                var payBack = Math.Min(debt, e.Lot.Hours);
                debt -= payBack;
                if (e.Lot.Hours - payBack > 0)
                    open.Add(new OpenLot(e.Lot.UsableTo, e.Lot.Hours - payBack, e.Lot.AccountStart, e.Lot.IsTransferred));
            }
            else
            {
                var needed = e.Use!.Hours;
                foreach (var lot in open.OrderBy(l => l.IsTransferred ? 0 : 1).ThenBy(l => l.UsableTo))
                {
                    var take = Math.Min(needed, lot.Hours);
                    lot.Hours -= take;
                    needed -= take;
                    if (needed == 0)
                        break;
                }
                open.RemoveAll(l => l.Hours == 0);
                debt += needed;
            }
        }

        return (open, debt);
    }

    // One work schedule and how many calendar days of a month it covers
    public record SchedulePeriod(decimal WeeklyHours, int Days);

    // Splits a month into the periods each work schedule covers.
    // Days before the first schedule (not started yet) are not included.
    // A schedule with 0 hours gives a period with 0 weekly hours.
    public static List<SchedulePeriod> DaysPerSchedule(IReadOnlyList<WorkHour> schedules, DateOnly month)
    {
        var firstDay = FirstDayOfMonth(month);
        var lastDay = firstDay.AddMonths(1).AddDays(-1);
        var periods = new List<SchedulePeriod>();

        for (var i = 0; i < schedules.Count; i++)
        {
            // A schedule is valid from its ValidFrom until the day before the next schedule starts
            var validFrom = schedules[i].ValidFrom;
            var validTo = i + 1 < schedules.Count ? schedules[i + 1].ValidFrom.AddDays(-1) : DateOnly.MaxValue;

            var start = validFrom > firstDay ? validFrom : firstDay;
            var end = validTo < lastDay ? validTo : lastDay;
            if (end < start)
                continue; // this schedule is not valid in this month

            periods.Add(new SchedulePeriod(WeeklyHours(schedules[i]), end.DayNumber - start.DayNumber + 1));
        }
        return periods;
    }
    
    public static decimal ProRate(decimal fullMonthHours, int daysWorked, int daysInMonth)
        => RoundHours(fullMonthHours * daysWorked / daysInMonth);
    
    public static HolidayAccount NewAccountFor(
    string holidayType,
    string userId,
    DateOnly month,
    HolidayRuleSet rules)
{
    var isWeek6 = holidayType == Week6;

    var earningStartDay = isWeek6
        ? rules.Week6EarningStartDay
        : rules.Weeks1To5EarningStartDay;

    var earningStartMonth = isWeek6
        ? rules.Week6EarningStartMonth
        : rules.Weeks1To5EarningStartMonth;

    var earningEndDay = isWeek6
        ? rules.Week6EarningEndDay
        : rules.Weeks1To5EarningEndDay;

    var earningEndMonth = isWeek6
        ? rules.Week6EarningEndMonth
        : rules.Weeks1To5EarningEndMonth;

    var earningEndYearOffset = isWeek6
        ? rules.Week6EarningEndYearOffset
        : rules.Weeks1To5EarningEndYearOffset;

    var earningStartYear = month.Month >= earningStartMonth
        ? month.Year
        : month.Year - 1;

    var earningStart = new DateOnly(
        earningStartYear,
        earningStartMonth,
        earningStartDay);

    var earningEnd = new DateOnly(
        earningStartYear + earningEndYearOffset,
        earningEndMonth,
        earningEndDay);

    var usageStart = new DateOnly(
        earningStartYear + (isWeek6
            ? rules.Week6UsageStartYearOffset
            : rules.Weeks1To5UsageStartYearOffset),
        isWeek6 ? rules.Week6UsageStartMonth : rules.Weeks1To5UsageStartMonth,
        isWeek6 ? rules.Week6UsageStartDay : rules.Weeks1To5UsageStartDay);

    var usageEnd = new DateOnly(
        earningStartYear + (isWeek6
            ? rules.Week6UsageEndYearOffset
            : rules.Weeks1To5UsageEndYearOffset),
        isWeek6 ? rules.Week6UsageEndMonth : rules.Weeks1To5UsageEndMonth,
        isWeek6 ? rules.Week6UsageEndDay : rules.Weeks1To5UsageEndDay);

    var transferDeadline = new DateOnly(
        earningStartYear + (isWeek6
            ? rules.Week6TransferDeadlineYearOffset
            : rules.Weeks1To5TransferDeadlineYearOffset),
        isWeek6 ? rules.Week6TransferDeadlineMonth : rules.Weeks1To5TransferDeadlineMonth,
        isWeek6 ? rules.Week6TransferDeadlineDay : rules.Weeks1To5TransferDeadlineDay);

    return new HolidayAccount
    {
        HolidayType = holidayType,
        UserId = userId,
        EarningStart = earningStart,
        EarningEnd = earningEnd,
        UsageStart = usageStart,
        UsageEnd = usageEnd,
        TransferDeadline = transferDeadline
    };
}

    private bool AddEarned(
        string userId,
        DateOnly month,
        string holidayType,
        decimal weeklyHours,
        HolidayRuleSet ruleSet,
        decimal hours)
    {
        var account = GetOrCreateAccount(userId, holidayType, month, ruleSet);

        var alreadyAdded = db.HolidayTransactions.Any(t =>
            t.HolidayAccountId == account.Id &&
            t.Type == EarnedType &&
            t.PeriodMonth == month);

        if (alreadyAdded)
            return false;

        var now = clock.GetUtcNow().UtcDateTime;

        db.Insert(new HolidayTransaction
        {
            Id = Guid.NewGuid(),
            HolidayAccountId = account.Id,
            UserId = userId,
            Type = EarnedType,
            Hours = hours,
            TransactionDate = DateOnly.FromDateTime(now),
            PeriodMonth = month,
            WeeklyHoursUsed = weeklyHours,
            
            RuleValidFrom = ruleSet.ValidFrom,

            Reason = "Monthly holiday",
            CreatedBy = null,
            CreatedAt = now
        });
        
        ConvertNewAccrual(account, userId, month, hours);
        
        return true;
    }

    private HolidayAccount GetOrCreateAccount(string userId, string holidayType, DateOnly month, HolidayRuleSet ruleSet)
    {
        var template = NewAccountFor(holidayType, userId, month, ruleSet);

        var existing = db.HolidayAccounts.FirstOrDefault(a =>
            a.UserId == userId &&
            a.HolidayType == holidayType &&
            a.EarningStart == template.EarningStart);

        if (existing != null)
            return existing;

        template.Id = Guid.NewGuid();
        template.Status = HolidayAccountStatus.Open;;
        template.CreatedAt = clock.GetUtcNow().UtcDateTime;

        db.Insert(template);
        return template;
    }

    private HolidayRuleSet? FindRuleSet(DateOnly date)
    {
        return db.HolidayRuleSets
            .Where(r => r.IsActive && r.ValidFrom <= date)
            .OrderByDescending(r => r.ValidFrom)
            .FirstOrDefault();
    }
    
    // What a user earns in one month, before it is saved
    private record MonthEarning(
        decimal WeeklyHours,
        decimal Weeks1To5Hours,
        decimal Week6Hours);

    // Calculates the holiday for one month. Each work schedule counts for the calendar days it covers,
    // so starting, stopping or changing hours in the middle of a month earns only for those days.
    private MonthEarning? CalculateMonth(
        string userId,
        DateOnly month,
        HolidayRuleSet ruleSet)
    {
        var lastDay = month.AddMonths(1).AddDays(-1);

        var schedules = db.WorkHours
            .Where(w => w.UserId == userId && w.ValidFrom <= lastDay && w.IsActive)
            .OrderBy(w => w.ValidFrom)
            .ThenBy(w => w.CreatedAt)
            .ToList();

        var periods = DaysPerSchedule(schedules, month);

        if (periods.Sum(p => p.WeeklyHours * p.Days) == 0)
            return null;

        var daysInMonth = DateTime.DaysInMonth(month.Year, month.Month);

        decimal weeks1To5Hours = 0;
        decimal week6Hours = 0;

        foreach (var period in periods)
        {
            weeks1To5Hours += ProRate(
                CalculateWeeks1To5Hours(
                    period.WeeklyHours,
                    ruleSet.Weeks1To5EarningRate),
                period.Days,
                daysInMonth);

            if (ruleSet.Week6EarningRate > 0)
            {
                week6Hours += ProRate(
                    CalculateWeek6Hours(
                        period.WeeklyHours,
                        ruleSet.Week6EarningRate),
                    period.Days,
                    daysInMonth);
            }
        }

        return new MonthEarning(
            WeeklyHours(schedules[^1]),
            weeks1To5Hours,
            week6Hours);
    }

    public HolidayRuleSet? RuleSetOn(DateOnly date) => FindRuleSet(date);
    
    public decimal? RuleValueOn(string key, DateOnly date)
    {
        var ruleSet = FindRuleSet(date);

        if (ruleSet is null)
            return null;

        return key switch
        {
            NoticeMainHolidayMonthsKey => ruleSet.MainHolidayNoticePeriodMonths,
            NoticeOtherHolidayMonthsKey => ruleSet.OtherHolidayNoticePeriodMonths,
            _ => null
        };
    }
    
    private void EnsureUserExists(string userId)
    {
        if (!db.Users.Any(u => u.UserId == userId))
            throw new NotFoundException("User not found");
    }
}