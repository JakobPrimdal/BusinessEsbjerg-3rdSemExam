using Infrastructure;
using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using Infrastructure.Interfaces;
using LinqToDB;
using Service;
using Service.DTOs;
using Service.Interfaces;

namespace Api.Seed;

// Development only: a ready-made employee with real holiday data, so the frontend has something to show.
// Login: employee / password
public class DemoDataSeeder(
    ILoginDb loginDb,
    IPasswordHasher passwordHasher,
    IHolidayService holidayService,
    IHolidayTransferService holidayTransferService,
    HolidayDb holidayDb,
    IConfiguration configuration,
    TimeProvider clock,
    ILogger<DemoDataSeeder> logger)
{
    private const string Username = "employee";
    private const string Password = "password";
    private static readonly DateOnly EmployedFrom = new(2025, 9, 1);

    public async Task SeedAsync()
    {
        var user = await loginDb.GetUserByUsernameAsync(Username);
        if (user is null)
        {
            user = new User
            {
                UserId = Guid.NewGuid().ToString(),
                Username = Username,
                PasswordHash = passwordHasher.HashAndSaltPassword(Password),
                Role = UserRole.User,
                IsActive = true
            };
            await loginDb.AddUserAsync(user);
            
            var longDay = new WorkDayDTO("08:00", "15:30");
            var shortDay = new WorkDayDTO("08:00", "15:00");
            holidayService.ChangeWorkHours(new CreateWorkHourDTO(user.UserId, EmployedFrom, longDay, longDay, longDay, longDay, shortDay));

            logger.LogInformation("Demo employee '{Username}' created", Username);
        }

        // Earn holiday for every finished month since employment, through the same
        // service the monthly job uses. Safe to repeat: months already earned are skipped.
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var lastMonth = HolidayService.PreviousMonth(today);
        var added = 0;
        for (var month = EmployedFrom; month <= lastMonth; month = month.AddMonths(1))
        {
            if (holidayService.AddMonthlyHoliday(user.UserId, month))
                added++;
        }

        if (added > 0)
            logger.LogInformation("Demo employee '{Username}': holiday earned for {Count} month(s)", Username, added);

        // Will only work if the holiday ruleset is set to HolidayTransferEnabled = true
        await SeedHolidayTransferRequestAsync(user);
        
        await SeedActivityLogAsync(user);
    }

    // Example log rows spread over the last weeks, so the activity log page and its filters
    // can be tried before the real actions write logs. Only added while the log is empty.
    private async Task SeedActivityLogAsync(User employee)
    {
        if (holidayDb.ActivityLogs.Any())
            return;

        var adminName = configuration["Admin:Username"]?.Trim() ?? "";
        var admin = await loginDb.GetUserByUsernameAsync(adminName);
        var now = clock.GetUtcNow().UtcDateTime;

        void Add(User? who, int daysAgo, string action, string details) => holidayDb.Insert(new ActivityLog
        {
            Id = Guid.NewGuid(),
            UserId = who?.UserId,
            Username = who?.Username ?? ActivityLogService.SystemUsername,
            Action = action,
            Details = details,
            CreatedAt = now.AddDays(-daysAgo)
        });

        Add(admin, 20, ActivityLogActions.UserCreated, $"Oprettede brugeren {employee.Username} (Medarbejder)");
        Add(admin, 20, ActivityLogActions.WorkHoursAdded, $"Registrerede arbejdstid for {employee.Username}: 37 timer/uge fra 01.09.2025");
        Add(null, 14, ActivityLogActions.MonthlyHolidayAdded, "Månedlig ferie optjent for 1 bruger");
        Add(employee, 6, ActivityLogActions.HolidayRequested, "Anmodede om ferie 22.12.2026-31.12.2026 (uge 1-5)");
        Add(admin, 3, ActivityLogActions.RuleSetCreated, "Oprettede regelsæt gældende fra 01.09.2027");
        Add(admin, 1, ActivityLogActions.RuleSetToggled, "Deaktiverede regelsæt gældende fra 01.09.2027");

        logger.LogInformation("Demo activity log rows added");
    }
    
    
    private Task SeedHolidayTransferRequestAsync(User employee)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        // Find eligible weeks 1-5 accounts, newest period first.
        var accounts = holidayDb.HolidayAccounts
            .Where(a =>
                a.UserId == employee.UserId &&
                a.HolidayType == HolidayService.Weeks1To5 &&
                a.Status == HolidayAccountStatus.Open &&
                a.EarningEnd <= today &&
                a.TransferDeadline >= today)
            .OrderByDescending(a => a.EarningEnd)
            .ToList();

        foreach (var account in accounts)
        {
            // Do not create another request if one is already pending or approved.
            var existingRequest = holidayDb.HolidayTransferRequests
                .Any(r =>
                    r.SourceHolidayAccountId == account.Id &&
                    (r.Status == HolidayTransferRequestStatus.Pending ||
                     r.Status == HolidayTransferRequestStatus.Approved));

            if (existingRequest)
                continue;

            // Calculate the actual account balance from its transaction ledger.
            var transactions = holidayDb.HolidayTransactions
                .Where(t => t.HolidayAccountId == account.Id)
                .Select(t => t.Hours)
                .ToList();

            var balance = transactions.Sum();

            if (balance <= 0)
                continue;

            // Find the rule set used when the employee earned this holiday.
            var ruleValidFrom = holidayDb.HolidayTransactions
                .Where(t =>
                    t.HolidayAccountId == account.Id &&
                    t.Type == HolidayService.EarnedType &&
                    t.RuleValidFrom != null)
                .OrderBy(t => t.PeriodMonth)
                .Select(t => t.RuleValidFrom)
                .FirstOrDefault();

            if (ruleValidFrom is null)
                continue;

            var ruleSet = holidayDb.HolidayRuleSets
                .FirstOrDefault(r => r.ValidFrom == ruleValidFrom.Value);

            // Never modify an existing rule set just to make demo data work.
            if (ruleSet is null || !ruleSet.HolidayTransferEnabled)
                continue;

            if (ruleSet.MaximumTransferDays <= 0)
                continue;

            // Find the work schedule applicable on the agreement date.
            var schedule = holidayDb.WorkHours
                .Where(w =>
                    w.UserId == employee.UserId &&
                    w.IsActive &&
                    w.ValidFrom <= today)
                .OrderByDescending(w => w.ValidFrom)
                .ThenByDescending(w => w.CreatedAt)
                .FirstOrDefault();

            if (schedule is null)
                continue;

            var weekdays = new[]
            {
                DayOfWeek.Monday,
                DayOfWeek.Tuesday,
                DayOfWeek.Wednesday,
                DayOfWeek.Thursday,
                DayOfWeek.Friday
            };

            var workingDays = weekdays.Count(day => schedule.HoursOn(day) > 0);

            if (workingDays == 0)
                continue;

            var weeklyHours = HolidayService.WeeklyHours(schedule);
            var averageDayHours = weeklyHours / workingDays;

            // Calculate the maximum transferable hours using the applicable rule set.
            var maximumTransferHours = HolidayService.RoundHours(
                ruleSet.MaximumTransferDays * averageDayHours);

            // Include pending and approved requests when checking the maximum.
            var committedHours = holidayDb.HolidayTransferRequests
                .Where(r =>
                    r.SourceHolidayAccountId == account.Id &&
                    (r.Status == HolidayTransferRequestStatus.Pending ||
                     r.Status == HolidayTransferRequestStatus.Approved))
                .Select(r => r.Hours)
                .ToList()
                .Sum();

            var remainingMaximumHours = maximumTransferHours - committedHours;

            if (remainingMaximumHours <= 0)
                continue;

            // Pending requests reserve hours but have not yet been deducted
            // from the account ledger.
            var pendingHours = holidayDb.HolidayTransferRequests
                .Where(r =>
                    r.SourceHolidayAccountId == account.Id &&
                    r.Status == HolidayTransferRequestStatus.Pending)
                .Select(r => r.Hours)
                .ToList()
                .Sum();

            var availableBalance = balance - pendingHours;

            if (availableBalance <= 0)
                continue;

            // Seed approximately one working day, subject to all limits.
            var transferHours = HolidayService.RoundHours(Math.Min(averageDayHours, Math.Min(remainingMaximumHours, availableBalance)));

            if (transferHours <= 0)
                continue;

            holidayTransferService.CreateTransferRequest(
                employee.UserId,
                new CreateHolidayTransferRequestDTO(
                    SourceHolidayAccountId: account.Id,
                    Hours: transferHours,
                    AgreementDate: today,
                    WrittenAgreementReference: "Demo written agreement"
                ));

            logger.LogInformation("Demo holiday transfer request created for employee '{Username}' with {Hours} hours", employee.Username, transferHours);

            return Task.CompletedTask;
        }

        logger.LogWarning("No eligible holiday account found for demo transfer request for employee '{Username}'", employee.Username);

        return Task.CompletedTask;
    }
}