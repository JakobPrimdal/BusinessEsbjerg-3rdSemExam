using Infrastructure;
using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using LinqToDB;
using Microsoft.Data.Sqlite;
using Service;
using Service.DTOs;

namespace IntegrationTests;

// A fresh database file with the real services, shared by the tests for the accountant's pending list.
// "Now" is Sunday 15 November 2026, 12:00 UTC.
public sealed class PendingRequestTestDatabase : IDisposable
{
    public static readonly DateTimeOffset Now = new(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly string _dbPath;

    public HolidayDb Db { get; }
    public HolidayService Holiday { get; }
    public HolidayRequestService Requests { get; }
    public HolidayDecisionService Decisions { get; }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    public PendingRequestTestDatabase()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"pending-requests-{Guid.NewGuid():N}.db");
        Db = new HolidayDb(new DataOptions<HolidayDb>(new DataOptions().UseSQLite($"Data Source={_dbPath}")));

        Db.CreateTable<User>();
        Db.CreateTable<HolidayRuleSet>();
        Db.CreateTable<WorkHour>();
        Db.CreateTable<HolidayAccount>();
        Db.CreateTable<HolidayTransaction>();
        Db.CreateTable<HolidayRequest>();
        Db.CreateTable<HolidayTransferRequest>();
        Db.CreateTable<ClosedDay>();
        Db.CreateTable<ActivityLog>();
        Db.Insert(RuleSet());

        var clock = new FixedClock(Now);
        var activityLog = new ActivityLogService(Db, clock);
        Holiday = new HolidayService(Db, clock, activityLog);
        var closedDays = new ClosedDayService(Db, activityLog);
        Requests = new HolidayRequestService(Db, Holiday, closedDays, activityLog, clock);
        Decisions = new HolidayDecisionService(Db, Holiday, Requests, closedDays, clock, activityLog);
    }

    public void Dispose()
    {
        Db.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }

    // An employee who has worked 7.4 hours every weekday since 1 September 2025, so they have earned holiday
    public string CreateEmployee(string username)
    {
        var userId = Guid.NewGuid().ToString();
        Db.Insert(new User
        {
            UserId = userId,
            Username = username,
            PasswordHash = "not-used-here",
            Role = UserRole.User,
            IsActive = true
        });

        var day = WorkScheduleHelper.WorkDay(7.4m);
        Holiday.ChangeWorkHours(new CreateWorkHourDTO(userId, new DateOnly(2025, 9, 1), day, day, day, day, day));
        return userId;
    }

    // Saves a request directly, so a test can choose when it was sent and what status it has
    public HolidayRequest AddRequest(string userId, DateOnly start, DateOnly end, DateTime sentAt,
        string status = HolidayRequestStatus.Pending, string holidayType = HolidayService.Weeks1To5)
    {
        var request = new HolidayRequest
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            HolidayType = holidayType,
            StartDate = start,
            EndDate = end,
            Hours = HolidayRequestService.CalculateCost(start, end, Requests.SchedulesFor(userId)).Hours,
            Status = status,
            CreatedAt = sentAt
        };
        Db.Insert(request);
        return request;
    }

    public void Deactivate(string userId)
        => Db.Users.Where(u => u.UserId == userId).Set(u => u.IsActive, false).Update();

    private static HolidayRuleSet RuleSet() => new()
    {
        Id = Guid.NewGuid(),
        ValidFrom = new DateOnly(2020, 9, 1),
        CreatedBy = "integration-test",
        CreatedAt = DateTime.UtcNow,
        IsActive = true,
        Weeks1To5EarningRate = 2.08m,
        Week6EarningRate = 3.083m,
        Weeks1To5EarningStartDay = 1, Weeks1To5EarningStartMonth = 9,
        Weeks1To5EarningEndDay = 31, Weeks1To5EarningEndMonth = 8, Weeks1To5EarningEndYearOffset = 1,
        Week6EarningStartDay = 1, Week6EarningStartMonth = 1,
        Week6EarningEndDay = 31, Week6EarningEndMonth = 12, Week6EarningEndYearOffset = 0,
        Weeks1To5UsageStartDay = 1, Weeks1To5UsageStartMonth = 9, Weeks1To5UsageStartYearOffset = 0,
        Weeks1To5UsageEndDay = 31, Weeks1To5UsageEndMonth = 12, Weeks1To5UsageEndYearOffset = 1,
        Week6UsageStartDay = 1, Week6UsageStartMonth = 5, Week6UsageStartYearOffset = 1,
        Week6UsageEndDay = 30, Week6UsageEndMonth = 4, Week6UsageEndYearOffset = 2,
        Weeks1To5TransferDeadlineDay = 31, Weeks1To5TransferDeadlineMonth = 12, Weeks1To5TransferDeadlineYearOffset = 1,
        Week6TransferDeadlineDay = 30, Week6TransferDeadlineMonth = 9, Week6TransferDeadlineYearOffset = 2,
        MainHolidayStartDay = 1, MainHolidayStartMonth = 5, MainHolidayEndDay = 30, MainHolidayEndMonth = 9,
        HolidayTransferEnabled = false,
        MaximumTransferDays = 5,
        SickWaitingDays = 0,
        MainHolidayNoticePeriodMonths = 3,
        OtherHolidayNoticePeriodMonths = 1
    };
}