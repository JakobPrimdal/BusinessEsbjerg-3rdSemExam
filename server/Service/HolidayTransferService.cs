using Infrastructure;
using Infrastructure.Entities;
using LinqToDB;
using Service.DTOs;
using Service.Exceptions;
using Service.Interfaces;

namespace Service;

public class HolidayTransferService(HolidayDb db, TimeProvider clock, IActivityLogService activityLog) : IHolidayTransferService
{
    public HolidayTransferRequestDTO CreateTransferRequest(string userId, CreateHolidayTransferRequestDTO dto)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new BadRequestException("UserId is required");

        var account = db.HolidayAccounts.FirstOrDefault(a => a.Id == dto.SourceHolidayAccountId && a.UserId == userId)
            ?? throw new NotFoundException("The holiday account was not found");

        ValidateSourceAccount(account);

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        var agreementReference = ValidateAgreement(dto, account, today);

        var ruleSet = GetApplicableRuleSet(account);

        if (!ruleSet.HolidayTransferEnabled)
            throw new BadRequestException("Only the 5th and 6th weeks of holiday can be transferred");

        var maximumHours = MaximumTransferHours(account, ruleSet, dto.AgreementDate);

        if (dto.Hours <= 0 || dto.Hours != HolidayService.RoundHours(dto.Hours))
            throw new BadRequestException("The number of hours must be positive and have no more than two decimal places");

        using var transaction = db.BeginTransaction();

        // Includes both pending and approved requests.
        // Approved transfers are also deducted from the account ledger.
        var committedHours = db.HolidayTransferRequests
            .Where(r =>
                r.SourceHolidayAccountId == account.Id &&
                (r.Status == HolidayTransferRequestStatus.Pending ||
                 r.Status == HolidayTransferRequestStatus.Approved))
            .Select(r => r.Hours)
            .ToList()
            .Sum();

        // Pending requests reserve hours, but have not yet been deducted from the account ledger.
        var pendingHours = db.HolidayTransferRequests
            .Where(r =>
                r.SourceHolidayAccountId == account.Id &&
                r.Status == HolidayTransferRequestStatus.Pending)
            .Select(r => r.Hours)
            .ToList()
            .Sum();

        var ledgerBalance = AccountBalance(account.Id);

        if (dto.Hours + pendingHours > ledgerBalance)
            throw new BadRequestException("The holiday account does not have sufficient remaining balance for the transfer");

        // MaximumTransferDays comes from the applicable HolidayRuleSet.
        if (dto.Hours + committedHours > maximumHours)
            throw new BadRequestException("The total transfer exceeds the maximum number of days allowed by the holiday rule set");

        var request = new HolidayTransferRequest
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SourceHolidayAccountId = account.Id,
            Hours = dto.Hours,
            AgreementDate = dto.AgreementDate,
            WrittenAgreementReference = agreementReference,
            Status = HolidayTransferRequestStatus.Pending,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };

        db.Insert(request);

        activityLog.Log(userId, ActivityLogActions.TransferRequested, $"Anmodede om overførsel af {request.Hours:0.##} timer fra {account.HolidayType} ({account.EarningStart:dd.MM.yyyy}-{account.EarningEnd:dd.MM.yyyy})");

        transaction.Commit();

        return new HolidayTransferRequestDTO(
            request.Id,
            request.SourceHolidayAccountId,
            request.Hours,
            request.AgreementDate,
            request.Status,
            request.CreatedAt,
            request.DecisionReason);
    }


    public List<HolidayTransferRequestDTO> GetTransferRequestsByUser(string userId)
    {
        return db.HolidayTransferRequests
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .ToList()
            .Select(r => new HolidayTransferRequestDTO(
                r.Id,
                r.SourceHolidayAccountId,
                r.Hours,
                r.AgreementDate,
                r.Status,
                r.CreatedAt,
                r.DecisionReason))
            .ToList();
    }


    // Revalidates a request immediately before accountant approval.
    public void ValidateForDecision(HolidayTransferRequest request, HolidayAccount account)
    {
        ValidateSourceAccount(account);

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        if (request.AgreementDate > today || request.AgreementDate > account.TransferDeadline)
            throw new BadRequestException("The agreement date must not be in the future and must be within the transfer deadline");

        if (account.HolidayType == HolidayService.Weeks1To5 && request.AgreementDate < account.EarningEnd)
            throw new BadRequestException("The agreement to transfer the 5th week of holiday must be made after the holiday period has ended");

        var ruleSet = GetApplicableRuleSet(account);

        if (!ruleSet.HolidayTransferEnabled)
            throw new BadRequestException("Holiday transfers are not enabled in the applicable rule set");

        var maximumHours = MaximumTransferHours(account, ruleSet, request.AgreementDate);

        var committedHours = db.HolidayTransferRequests
            .Where(r =>
                r.SourceHolidayAccountId == account.Id &&
                (r.Status == HolidayTransferRequestStatus.Pending ||
                 r.Status == HolidayTransferRequestStatus.Approved))
            .Select(r => r.Hours)
            .ToList()
            .Sum();

        if (committedHours > maximumHours)
            throw new BadRequestException("The total transfer exceeds the maximum number of days allowed by the holiday rule set");

        // Other pending requests still reserve their hours.
        var otherPendingHours = db.HolidayTransferRequests
            .Where(r =>
                r.SourceHolidayAccountId == account.Id &&
                r.Status == HolidayTransferRequestStatus.Pending &&
                r.Id != request.Id)
            .Select(r => r.Hours)
            .ToList()
            .Sum();

        if (AccountBalance(account.Id) - otherPendingHours < request.Hours)
            throw new BadRequestException("The holiday account does not have sufficient remaining balance for the transfer");
    }
    
    
    private HolidayRuleSet GetApplicableRuleSet(HolidayAccount account)
    {
        var validFrom = db.HolidayTransactions
            .Where(t =>
                t.HolidayAccountId == account.Id &&
                t.Type == HolidayService.EarnedType &&
                t.RuleValidFrom != null)
            .OrderBy(t => t.PeriodMonth)
            .Select(t => t.RuleValidFrom)
            .FirstOrDefault();

        if (validFrom is null)
            throw new BadRequestException("The applicable holiday rule set for the holiday account could not be found");

        return db.HolidayRuleSets.FirstOrDefault(r => r.ValidFrom == validFrom.Value) 
               ?? throw new BadRequestException("The applicable holiday rule set for the holiday account could not be found");
    }


    // Calculates the current balance directly from the account's ledger.
    private decimal AccountBalance(Guid accountId)
    {
        return db.HolidayTransactions
            .Where(t => t.HolidayAccountId == accountId)
            .Select(t => t.Hours)
            .ToList()
            .Sum();
    }


    // Converts MaximumTransferDays into hours using the employee's applicable work schedule.
    private decimal MaximumTransferHours(
        HolidayAccount account,
        HolidayRuleSet ruleSet,
        DateOnly scheduleDate)
    {
        if (ruleSet.MaximumTransferDays <= 0)
            return 0;

        var schedule = db.WorkHours
            .Where(w =>
                w.UserId == account.UserId &&
                w.IsActive &&
                w.ValidFrom <= scheduleDate)
            .OrderByDescending(w => w.ValidFrom)
            .ThenByDescending(w => w.CreatedAt)
            .FirstOrDefault()
            ?? throw new BadRequestException("No applicable work schedule was found for the employee");

        var weekdays = new[]
        {
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
            DayOfWeek.Friday
        };

        var workingDays = weekdays.Count(day =>
            schedule.HoursOn(day) > 0);

        if (workingDays == 0)
            throw new BadRequestException("No applicable work schedule was found for the employee");

        var averageDayHours = HolidayService.WeeklyHours(schedule) / workingDays;

        return HolidayService.RoundHours(ruleSet.MaximumTransferDays * averageDayHours);
    }

    
    private static void ValidateSourceAccount(HolidayAccount account)
    {
        if (account.HolidayType is not (
            HolidayService.Weeks1To5 or HolidayService.Week6))
        {
            throw new BadRequestException("Only the 5th and 6th weeks of holiday can be transferred");
        }

        if (account.Status != HolidayAccountStatus.Open)
            throw new BadRequestException("The holiday account is not open for transfers");
    }
    
    
    private static string ValidateAgreement(
        CreateHolidayTransferRequestDTO dto,
        HolidayAccount account,
        DateOnly today)
    {
        var reference = dto.WrittenAgreementReference?.Trim() ?? "";

        if (reference.Length == 0)
            throw new BadRequestException("Documentation of the written agreement is required");

        if (reference.Length > 500)
            throw new BadRequestException("The written agreement reference must not exceed 500 characters");

        if (dto.AgreementDate > today || dto.AgreementDate > account.TransferDeadline)
            throw new BadRequestException("The agreement date must not be in the future and must be within the transfer deadline");

        if (account.HolidayType == HolidayService.Weeks1To5 && dto.AgreementDate < account.EarningEnd)
            throw new BadRequestException("The agreement date must not be in the future and must be within the transfer deadline");

        return reference;
    }
}