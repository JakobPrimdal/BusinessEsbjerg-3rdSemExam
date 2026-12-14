using Infrastructure;
using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using LinqToDB;
using Microsoft.Data.Sqlite;
using Service;
using Service.DTOs;
using Service.Exceptions;

namespace IntegrationTests;

// The unit tests check the formulas on their own. These tests check that the service
// reads work hours and rules from the database, calculates correctly and saves the result.
public class TestHolidayServiceWithDatabase : IDisposable
{
    private readonly string _dbPath;
    private readonly HolidayDb _db;
    private readonly HolidayService _sut;

    // A fake clock so now is always the same in the tests
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    public TestHolidayServiceWithDatabase()
    {
        // Arrange - a new database with the tables and the two holiday rules
        _dbPath = Path.Combine(Path.GetTempPath(), $"holiday-service-{Guid.NewGuid():N}.db");
        var options = new DataOptions<HolidayDb>(new DataOptions().UseSQLite($"Data Source={_dbPath}"));
        _db = new HolidayDb(options);

        _db.CreateTable<User>();
        _db.CreateTable<HolidayRuleSet>();
        _db.CreateTable<WorkHour>();
        _db.CreateTable<HolidayAccount>();
        _db.CreateTable<HolidayTransaction>();
        _db.CreateTable<HolidayRequest>();
        _db.CreateTable<ActivityLog>(); 
        
        _db.Insert(CreateRuleSet(new DateOnly(2020, 9, 1)));

        var clock = new FixedClock(new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero));
        _sut = new HolidayService(_db, clock, new ActivityLogService(_db, clock)); 
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }

    private static HolidayRuleSet CreateRuleSet(
        DateOnly validFrom,
        decimal weeks1To5EarningRate = 2.08m,
        decimal week6EarningRate = 3.083m)
    {
        return new HolidayRuleSet
        {
            Id = Guid.NewGuid(),
            ValidFrom = validFrom,
            CreatedBy = "integration-test",
            CreatedAt = DateTime.UtcNow,
            IsActive = true,

            Weeks1To5EarningRate = weeks1To5EarningRate,
            Week6EarningRate = week6EarningRate,

            // Weeks 1-5 earning period: September 1 - August 31
            Weeks1To5EarningStartDay = 1,
            Weeks1To5EarningStartMonth = 9,
            Weeks1To5EarningEndDay = 31,
            Weeks1To5EarningEndMonth = 8,
            Weeks1To5EarningEndYearOffset = 1,

            // Week 6 earning period: January 1 - December 31
            Week6EarningStartDay = 1,
            Week6EarningStartMonth = 1,
            Week6EarningEndDay = 31,
            Week6EarningEndMonth = 12,
            Week6EarningEndYearOffset = 0,

            // Weeks 1-5 usage period
            Weeks1To5UsageStartDay = 1,
            Weeks1To5UsageStartMonth = 9,
            Weeks1To5UsageStartYearOffset = 0,
            Weeks1To5UsageEndDay = 31,
            Weeks1To5UsageEndMonth = 12,
            Weeks1To5UsageEndYearOffset = 1,

            // Week 6 usage period
            Week6UsageStartDay = 1,
            Week6UsageStartMonth = 5,
            Week6UsageStartYearOffset = 1,
            Week6UsageEndDay = 30,
            Week6UsageEndMonth = 4,
            Week6UsageEndYearOffset = 2,

            // Transfer deadlines
            Weeks1To5TransferDeadlineDay = 31,
            Weeks1To5TransferDeadlineMonth = 12,
            Weeks1To5TransferDeadlineYearOffset = 1,

            Week6TransferDeadlineDay = 30,
            Week6TransferDeadlineMonth = 9,
            Week6TransferDeadlineYearOffset = 2,
            
            // Main holiday period
            MainHolidayStartDay = 1,
            MainHolidayStartMonth = 5,
            MainHolidayEndDay = 30,
            MainHolidayEndMonth = 9,

            // Holiday transfer
            HolidayTransferEnabled = false,
            MaximumTransferDays = 5,

            // Other rules
            SickWaitingDays = 0,
            MainHolidayNoticePeriodMonths = 3,
            OtherHolidayNoticePeriodMonths = 1
        };
    }
    
    private string CreateUser()
    {
        var userId = Guid.NewGuid().ToString();
        _db.Insert(new User
        {
            UserId = userId,
            Username = "user" + userId[..8],
            PasswordHash = "not-used-here",
            Role = UserRole.User
        });
        return userId;
    }

    // Same hours every weekday, nothing in the weekend
    private void AddWorkWeek(string userId, DateOnly validFrom, decimal hoursPerDay)
    {
        var day = WorkScheduleHelper.WorkDay(hoursPerDay);
        _sut.ChangeWorkHours(new CreateWorkHourDTO(userId, validFrom, day, day, day, day, day));
    }
    
    private void InsertSchedule(string userId, DateOnly validFrom, decimal hoursPerDay, bool isActive = true)
    {
        var day = WorkScheduleHelper.WorkDay(hoursPerDay);
        _db.Insert(new WorkHour
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ValidFrom = validFrom,
            MonStart = day.Start, MonEnd = day.End,
            TueStart = day.Start, TueEnd = day.End,
            WedStart = day.Start, WedEnd = day.End,
            ThuStart = day.Start, ThuEnd = day.End,
            FriStart = day.Start, FriEnd = day.End,
            IsActive = isActive,
            CreatedAt = DateTime.UtcNow
        });
    }
    

    [Fact]
    public void AddWorkHours_ValidWeek_IsSavedInDatabase()
    {
        // Arrange
        var userId = CreateUser();

        // Act
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 7.4m);

        // Assert: read it back from the database
        var saved = Assert.Single(_db.WorkHours.Where(w => w.UserId == userId).ToList());
        Assert.Equal(37m, HolidayService.WeeklyHours(saved));
    }

    [Theory]
    [InlineData("08:00", "08:00")]
    [InlineData("15:00", "08:00")]
    [InlineData("8", "15:00")]
    [InlineData("08:00", null)]
    public void AddWorkHours_InvalidTimes_ThrowsAndSavesNothing(string start, string? end)
    {
        // Arrange
        var userId = CreateUser();
        var normal = WorkScheduleHelper.WorkDay(7.4m);
        var dto = new CreateWorkHourDTO(userId, new DateOnly(2026, 1, 1),
            new WorkDayDTO(start, end), normal, normal, normal, normal);

        // Act + Assert
        Assert.Throws<BadRequestException>(() => _sut.ChangeWorkHours(dto));
        Assert.False(_db.WorkHours.Any(w => w.UserId == userId));
    }

    [Fact]
    public void AddWorkHours_UnknownUser_ThrowsNotFound()
    {
        var day = WorkScheduleHelper.WorkDay(7.4m);
        var dto = new CreateWorkHourDTO(Guid.NewGuid().ToString(), new DateOnly(2026, 1, 1), day, day, day, day, day);

        Assert.Throws<NotFoundException>(() => _sut.ChangeWorkHours(dto));
    }
    
    [Fact]
    public void ChangeWorkHours_FirstSchedule_MayStartInThePast()
    {
        var userId = CreateUser();
        var day = WorkScheduleHelper.WorkDay(7.4m);

        _sut.ChangeWorkHours(new CreateWorkHourDTO(userId, new DateOnly(2026, 1, 1), day, day, day, day, day), null);

        Assert.Equal(1, _db.WorkHours.Count(w => w.UserId == userId));
    }

    [Fact]
    public void ChangeWorkHours_ChangeStartingInThePast_ThrowsAndKeepsHistory()
    {
        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 7.4m);
        var day = WorkScheduleHelper.WorkDay(3.7m);
        var dto = new CreateWorkHourDTO(userId, new DateOnly(2026, 11, 14), day, day, day, day, day);

        var ex = Assert.Throws<BadRequestException>(() => _sut.ChangeWorkHours(dto, null));

        Assert.Equal("The change can only be valid from today or later", ex.Message);
        Assert.Equal(1, _db.WorkHours.Count(w => w.UserId == userId));
    }
    
    [Fact]
    public void ChangeWorkHours_ToPartTime_KeepsRemainingHolidayDays()
    {
        // Arrange: 37 h/week = 7.4 h/day, 74 h left = 10 days
        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 7.4m);
        var accountId = Guid.NewGuid();
        _db.Insert(new HolidayAccount
        {
            Id = accountId, UserId = userId, HolidayType = HolidayService.Weeks1To5,
            EarningStart = new DateOnly(2026, 9, 1), EarningEnd = new DateOnly(2027, 8, 31),
            UsageStart = new DateOnly(2026, 9, 1), UsageEnd = new DateOnly(2027, 12, 31),
            TransferDeadline = new DateOnly(2027, 12, 31), Status = HolidayAccountStatus.Open, CreatedAt = DateTime.UtcNow
        });
        _db.Insert(new HolidayTransaction
        {
            Id = Guid.NewGuid(), HolidayAccountId = accountId, UserId = userId,
            Type = HolidayService.EarnedType, Hours = 74m,
            TransactionDate = new DateOnly(2026, 11, 1), PeriodMonth = new DateOnly(2026, 10, 1),
            CreatedAt = DateTime.UtcNow
        });

        // Act: 25 h/week = 5 h/day from Monday 16 Nov 2026
        AddWorkWeek(userId, new DateOnly(2026, 11, 16), 5m);

        // Assert: still 10 days, now 50 h. Old lines untouched, history kept.
        Assert.Equal(74m, _sut.GetBalance(userId).Weeks1To5Hours); // today: the change is not in effect yet
        var onMonday = new FixedClock(new DateTimeOffset(2026, 11, 16, 12, 0, 0, TimeSpan.Zero));
        var sutOnMonday = new HolidayService(_db, onMonday, new ActivityLogService(_db, onMonday));
        Assert.Equal(50m, sutOnMonday.GetBalance(userId).Weeks1To5Hours);
        var adjustment = Assert.Single(_db.HolidayTransactions
            .Where(t => t.UserId == userId && t.Type == HolidayService.AdjustmentType).ToList());
        Assert.Equal(-24m, adjustment.Hours);
        Assert.Equal(2, _db.WorkHours.Count(w => w.UserId == userId));
    }
    
    
    [Fact]
    public void ChangeWorkHours_AllDaysOff_Throws()
    {
        var userId = CreateUser();
        var off = new WorkDayDTO(null, null);

        var ex = Assert.Throws<BadRequestException>(() =>
            _sut.ChangeWorkHours(new CreateWorkHourDTO(userId, new DateOnly(2026, 1, 1), off, off, off, off, off)));

        Assert.Equal("A schedule needs at least one working day", ex.Message);
        Assert.False(_db.WorkHours.Any(w => w.UserId == userId));
    }

    [Fact]
    public void ChangeWorkHours_ChangeNotOnMonday_Throws()
    {
        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 7.4m);
        var day = WorkScheduleHelper.WorkDay(5m);

        // Tuesday 17 Nov 2026 (the clock is Sunday 15 Nov)
        var ex = Assert.Throws<BadRequestException>(() =>
            _sut.ChangeWorkHours(new CreateWorkHourDTO(userId, new DateOnly(2026, 11, 17), day, day, day, day, day)));

        Assert.Equal("A schedule change must start on a monday", ex.Message);
        Assert.Equal(1, _db.WorkHours.Count(w => w.UserId == userId));
    }

    [Fact]
    public void ChangeWorkHours_LaterScheduleExists_Throws()
    {
        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 7.4m);
        AddWorkWeek(userId, new DateOnly(2026, 12, 7), 5m);
        var day = WorkScheduleHelper.WorkDay(3.7m);
        
        var ex = Assert.Throws<BadRequestException>(() =>
            _sut.ChangeWorkHours(new CreateWorkHourDTO(userId, new DateOnly(2026, 11, 23), day, day, day, day, day)));

        Assert.Equal("A later schedule already exists for this employee", ex.Message);
        Assert.Equal(2, _db.WorkHours.Count(w => w.UserId == userId));
    }
    
        [Fact]
    public void ChangeWorkHours_WithUndecidedRequest_Throws()
    {
        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 7.4m);
        _db.Insert(new HolidayRequest
        {
            Id = Guid.NewGuid(), UserId = userId, HolidayType = HolidayService.Weeks1To5,
            StartDate = new DateOnly(2026, 12, 21), EndDate = new DateOnly(2026, 12, 21), Hours = 7.4m,
            Status = HolidayRequestStatus.Pending, CreatedAt = DateTime.UtcNow
        });
        var day = WorkScheduleHelper.WorkDay(5m);

        var ex = Assert.Throws<BadRequestException>(() =>
            _sut.ChangeWorkHours(new CreateWorkHourDTO(userId, new DateOnly(2026, 11, 16), day, day, day, day, day)));

        Assert.Equal("The employee has undecided holiday requests that must be decided first", ex.Message);
        Assert.Equal(1, _db.WorkHours.Count(w => w.UserId == userId));
    }

    [Fact]
    public void AddMonthlyHoliday_MonthBeforeAPlannedChange_IsConvertedToo()
    {
        // Arrange: full time, October earned, then a change to 5 h/day from Monday 7 Dec (the clock is 15 Nov)
        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 7.4m);
        _sut.AddMonthlyHoliday(userId, new DateOnly(2026, 10, 1));
        var october = _sut.GetBalance(userId).Weeks1To5Hours;
        AddWorkWeek(userId, new DateOnly(2026, 12, 7), 5m);

        // Act: the monthly job writes November later, in the old hours
        _sut.AddMonthlyHoliday(userId, new DateOnly(2026, 11, 1));
        var november = _sut.GetBalance(userId).Weeks1To5Hours - october; // the change is not in effect on 15 Nov

        // Assert: from 7 Dec both months are counted in 5 h days
        var onChangeDay = new FixedClock(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));
        var sutOnChangeDay = new HolidayService(_db, onChangeDay, new ActivityLogService(_db, onChangeDay));
        var expected = HolidayService.RoundHours(october * 5m / 7.4m) + HolidayService.RoundHours(november * 5m / 7.4m);
        Assert.Equal(expected, sutOnChangeDay.GetBalance(userId).Weeks1To5Hours);
    }
    
    [Fact]
    public void AddMonthlyHoliday_FullTimeEmployee_SavesCorrectHours()
    {
        // Arrange: 37 hours a week from January
        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 7.4m);

        // Act
        bool added = _sut.AddMonthlyHoliday(userId, new DateOnly(2026, 3, 1));
        var balance = _sut.GetBalance(userId);

        // Assert
        Assert.True(added);
        Assert.Equal(15.39m, balance.Weeks1To5Hours); // 2.08 * 37 / 5 
        Assert.Equal(3.08m, balance.Week6Hours);      // full time gets the full rule value, 3.083 -> 3.08
    }

    [Fact]
    public void AddMonthlyHoliday_PartTimeEmployee_GetsProportionalHours()
    {
        // Arrange: 18.5 hours a week (halftime)
        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 3.7m);

        // Act
        _sut.AddMonthlyHoliday(userId, new DateOnly(2026, 3, 1));
        var balance = _sut.GetBalance(userId);

        // Assert: exactly half of a full-time employee
        Assert.Equal(7.70m, balance.Weeks1To5Hours); 
        Assert.Equal(1.54m, balance.Week6Hours);     
    }

    [Fact]
    public void AddMonthlyHoliday_WorkHoursChanged_UsesNewestSchedule()
    {
        // Arrange: full time from January, then half time from March
        var userId = CreateUser();
        InsertSchedule(userId, new DateOnly(2026, 1, 1), 7.4m);
        InsertSchedule(userId, new DateOnly(2026, 3, 1), 3.7m);

        // Act: holiday for March
        _sut.AddMonthlyHoliday(userId, new DateOnly(2026, 3, 1));
        var balance = _sut.GetBalance(userId);

        // Assert: March is calculated with the new 18.5 hour week
        Assert.Equal(7.70m, balance.Weeks1To5Hours);
    }

    [Fact]
    public void AddMonthlyHoliday_RuleChanged_UsesNewestRule()
    {
        // Arrange: from 2027 the rule changes to 2.5 days per month
        _db.Insert(CreateRuleSet(
            new DateOnly(2027, 1, 1),
            weeks1To5EarningRate: 2.5m));

        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 7.4m);

        // Act
        _sut.AddMonthlyHoliday(userId, new DateOnly(2027, 1, 1));
        var balance = _sut.GetBalance(userId);

        // Assert
        Assert.Equal(18.5m, balance.Weeks1To5Hours);
    }

    [Fact]
    public void AddMonthlyHoliday_SameMonthTwice_OnlyAddsOnce()
    {
        // Arrange
        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 7.4m);

        // Act:  the server restarts and the monthly job runs again
        bool first = _sut.AddMonthlyHoliday(userId, new DateOnly(2026, 3, 1));
        bool second = _sut.AddMonthlyHoliday(userId, new DateOnly(2026, 3, 1));
        var balance = _sut.GetBalance(userId);

        // Assert
        Assert.True(first);
        Assert.False(second);
        Assert.Equal(15.39m, balance.Weeks1To5Hours);
    }

    [Fact]
    public void AddMonthlyHoliday_TwoMonths_AddsUp()
    {
        // Arrange
        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 1, 1), 7.4m);

        // Act
        _sut.AddMonthlyHoliday(userId, new DateOnly(2026, 3, 1));
        _sut.AddMonthlyHoliday(userId, new DateOnly(2026, 4, 1));
        var balance = _sut.GetBalance(userId);

        // Assert
        Assert.Equal(30.78m, balance.Weeks1To5Hours); // 2 * 15.39
        Assert.Equal(6.16m, balance.Week6Hours);      // 2 * 3.08
    }

    [Fact]
    public void AddMonthlyHoliday_BeforeEmployeeStarted_AddsNothing()
    {
        // Arrange: starts working in March
        var userId = CreateUser();
        AddWorkWeek(userId, new DateOnly(2026, 3, 1), 7.4m);

        // Act: holiday for January
        bool added = _sut.AddMonthlyHoliday(userId, new DateOnly(2026, 1, 1));
        var balance = _sut.GetBalance(userId);

        // Assert
        Assert.False(added);
        Assert.Equal(0m, balance.Weeks1To5Hours);
        Assert.Empty(balance.Accounts);
    }
    
    [Fact]
    public void AddMonthlyHolidayForAll_OnlyUsersWithWorkHoursGetHoliday()
    {
        // Arrange: two employees with work hours, one without
        var anna = CreateUser();
        var bo = CreateUser();
        var noHours = CreateUser();
        AddWorkWeek(anna, new DateOnly(2026, 1, 1), 7.4m);
        AddWorkWeek(bo, new DateOnly(2026, 1, 1), 3.7m);

        // Act
        int count = _sut.AddMonthlyHolidayForAll(new DateOnly(2026, 3, 1));

        // Assert
        Assert.Equal(2, count);
        Assert.Equal(15.39m, _sut.GetBalance(anna).Weeks1To5Hours);
        Assert.Equal(7.70m, _sut.GetBalance(bo).Weeks1To5Hours);
        Assert.Equal(0m, _sut.GetBalance(noHours).Weeks1To5Hours);
    }
    
    
    [Fact]
    public void AddMonthlyHoliday_UsesCorrectHistoricalRuleSet()
    {
        // Arrange
        var septemberRules = CreateRuleSet(
            new DateOnly(2026, 9, 1),
            weeks1To5EarningRate: 2m);

        var januaryRules = CreateRuleSet(
            new DateOnly(2027, 1, 1),
            weeks1To5EarningRate: 4m);

        _db.Insert(septemberRules);
        _db.Insert(januaryRules);

        const string userId = "historical-rules-test";

        _db.Insert(new WorkHour
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ValidFrom = new DateOnly(2026, 9, 1),
            MonStart = "08:00", MonEnd = "16:00",
            TueStart = "08:00", TueEnd = "16:00",
            WedStart = "08:00", WedEnd = "16:00",
            ThuStart = "08:00", ThuEnd = "16:00",
            FriStart = "08:00", FriEnd = "13:00",
            CreatedAt = DateTime.UtcNow
        });

        var service = new HolidayService(_db, TimeProvider.System, new ActivityLogService(_db, TimeProvider.System)); // CHANGED

        // Act
        var decemberAdded = service.AddMonthlyHoliday(
            userId,
            new DateOnly(2026, 12, 1));

        var januaryAdded = service.AddMonthlyHoliday(
            userId,
            new DateOnly(2027, 1, 1));

        // Assert
        Assert.True(decemberAdded);
        Assert.True(januaryAdded);

        var transactions = (
            from t in _db.HolidayTransactions
            join a in _db.HolidayAccounts
                on t.HolidayAccountId equals a.Id
            where t.UserId == userId
                  && t.Type == HolidayService.EarnedType
                  && a.HolidayType == HolidayService.Weeks1To5
            orderby t.PeriodMonth
            select t
        ).ToList();

        Assert.Equal(2, transactions.Count);

        // December must use the September ruleset.
        Assert.Equal(new DateOnly(2026, 12, 1), transactions[0].PeriodMonth);
        Assert.Equal(septemberRules.ValidFrom, transactions[0].RuleValidFrom);
        Assert.Equal(14.80m, transactions[0].Hours);

        // January must use the January ruleset.
        Assert.Equal(new DateOnly(2027, 1, 1), transactions[1].PeriodMonth);
        Assert.Equal(januaryRules.ValidFrom, transactions[1].RuleValidFrom);
        Assert.Equal(29.60m, transactions[1].Hours);
    }

    
    // Work schedule activation tests

    [Fact]
    public void ChangeWorkHours_ActiveScheduleWithSameValidFrom_Throws()
    {
        // Arrange
        var userId = CreateUser();
        var validFrom = new DateOnly(2026, 11, 23);

        InsertSchedule(userId, validFrom, 7.4m);

        var day = WorkScheduleHelper.WorkDay(5m);
        var dto = new CreateWorkHourDTO(userId, validFrom, day, day, day, day, day);

        // Act
        var exception = Assert.Throws<BadRequestException>(() => _sut.ChangeWorkHours(dto));

        // Assert
        Assert.Contains("cannot have two work", exception.Message);
        Assert.Equal(1, _db.WorkHours.Count(w => w.UserId == userId));
    }

    [Fact]
    public void ChangeWorkHours_InactiveScheduleWithSameValidFrom_Succeeds()
    {
        // Arrange
        var userId = CreateUser();
        var validFrom = new DateOnly(2026, 11, 23);

        InsertSchedule(userId, validFrom, 7.4m, isActive: false);

        var day = WorkScheduleHelper.WorkDay(5m);
        var dto = new CreateWorkHourDTO(userId, validFrom, day, day, day, day, day);

        // Act
        var result = _sut.ChangeWorkHours(dto);

        // Assert
        Assert.True(result.IsActive);

        var schedules = _db.WorkHours
            .Where(w => w.UserId == userId)
            .ToList();

        Assert.Equal(2, schedules.Count);
        Assert.Single(schedules, w => w.IsActive);
        Assert.Single(schedules, w => !w.IsActive);
    }

    [Fact]
    public void ToggleWorkSchedule_ActiveSchedule_DeactivatesAndReactivates()
    {
        // Arrange
        var userId = CreateUser();
        var validFrom = new DateOnly(2026, 11, 23);

        AddWorkWeek(userId, validFrom, 7.4m);

        var schedule = _db.WorkHours.Single(w => w.UserId == userId);

        // Act - deactivate
        var deactivated = _sut.ToggleWorkSchedule(schedule.Id, "admin");

        // Assert
        Assert.False(deactivated.IsActive);
        Assert.False(_db.WorkHours.Single(w => w.Id == schedule.Id).IsActive);

        // Act - reactivate
        var activated = _sut.ToggleWorkSchedule(schedule.Id, "admin");

        // Assert
        Assert.True(activated.IsActive);
        Assert.True(_db.WorkHours.Single(w => w.Id == schedule.Id).IsActive);
    }

    [Fact]
    public void ToggleWorkSchedule_ActivatingDuplicateDate_Throws()
    {
        // Arrange
        var userId = CreateUser();
        var validFrom = new DateOnly(2026, 11, 23);

        InsertSchedule(userId, validFrom, 7.4m, isActive: true);
        InsertSchedule(userId, validFrom, 5m, isActive: false);

        var inactiveSchedule = _db.WorkHours.Single(w => w.UserId == userId && !w.IsActive);

        // Act
        var exception = Assert.Throws<BadRequestException>(() => _sut.ToggleWorkSchedule(inactiveSchedule.Id, "admin"));

        // Assert
        Assert.Contains("already has an active work schedule", exception.Message);

        Assert.False(_db.WorkHours.Single(w => w.Id == inactiveSchedule.Id).IsActive);

        Assert.Single(_db.WorkHours.Where(w => w.UserId == userId && w.IsActive).ToList());
    }

    [Fact]
    public void AddMonthlyHoliday_InactiveSchedule_IsIgnored()
    {
        // Arrange
        var userId = CreateUser();

        InsertSchedule(userId, new DateOnly(2026, 10, 1), 7.4m, isActive: false);

        // Act
        var added = _sut.AddMonthlyHoliday(userId, new DateOnly(2026, 10, 1));

        // Assert
        Assert.False(added);

        Assert.Empty(
            _db.HolidayTransactions
                .Where(t => t.UserId == userId &&
                            t.Type == HolidayService.EarnedType)
                .ToList());
    }

}