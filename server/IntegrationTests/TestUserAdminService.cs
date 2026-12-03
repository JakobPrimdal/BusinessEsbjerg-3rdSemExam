using Infrastructure;
using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using LinqToDB;
using Microsoft.Data.Sqlite;
using Service;
using Service.DTOs;
using Service.Exceptions;

namespace IntegrationTests;

// The admin's user management against a real database. "Today" is Wednesday 16 December 2026.
public class TestUserAdminService : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 16);

    private readonly string _dbPath;
    private readonly HolidayDb _db;
    private readonly HolidayService _holiday;
    private readonly UserAdminService _sut;
    private readonly string _adminId;

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    public TestUserAdminService()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"user-admin-{Guid.NewGuid():N}.db");
        _db = new HolidayDb(new DataOptions<HolidayDb>(new DataOptions().UseSQLite($"Data Source={_dbPath}")));

        _db.CreateTable<User>();
        _db.CreateTable<HolidayRuleSet>();
        _db.CreateTable<WorkHour>();
        _db.CreateTable<Salary>();
        _db.CreateTable<HolidayAccount>();
        _db.CreateTable<HolidayTransaction>();
        _db.CreateTable<HolidayRequest>();
        _db.CreateTable<ActivityLog>();
        _db.Insert(RuleSet());

        var clock = new FixedClock(new DateTimeOffset(Today.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero));
        var activityLog = new ActivityLogService(_db, clock);
        _holiday = new HolidayService(_db, clock, activityLog);
        _sut = new UserAdminService(_db, activityLog, clock);

        _adminId = CreateUser("admin", UserRole.Admin);
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }

    // GetUsers

    [Fact]
    public void GetUsers_ActiveFirst_WithTodaysHoursAndSalary()
    {
        var anna = CreateUser("anna");
        var bo = CreateUser("bo");
        AddHours(anna, new DateOnly(2026, 1, 1), 7.4m);
        AddHours(anna, new DateOnly(2027, 1, 1), 6m);        // starts later, not today's
        _sut.SetSalary(anna, new SetSalaryDTO(new DateOnly(2026, 1, 1), 30000m), _adminId);
        _sut.Deactivate(bo, _adminId);

        var users = _sut.GetUsers();

        Assert.Equal(["admin", "anna", "bo"], users.Select(u => u.Username));
        var annaRow = users.Single(u => u.Username == "anna");
        Assert.Equal(37m, annaRow.WeeklyHours);
        Assert.Equal(30000m, annaRow.MonthlySalary);
        Assert.False(users.Single(u => u.Username == "bo").IsActive);
    }

    // ChangeRole

    [Fact]
    public void ChangeRole_SavesTheRoleAndLogsIt()
    {
        var anna = CreateUser("anna");

        var result = _sut.ChangeRole(anna, "Accountant", _adminId);

        Assert.Equal(UserRole.Accountant, result.Role.Id);
        Assert.Equal(UserRole.Accountant, _db.Users.Single(u => u.UserId == anna).Role);
        var log = Assert.Single(_db.ActivityLogs.Where(l => l.Action == ActivityLogActions.UserRoleChanged).ToList());
        Assert.Equal(_adminId, log.UserId);
        Assert.Contains("fra Medarbejder til Ferieansvarlig", log.Details);
    }

    [Fact]
    public void ChangeRole_OwnAccount_IsRefused()
    {
        var ex = Assert.Throws<BadRequestException>(() => _sut.ChangeRole(_adminId, "User", _adminId));
        Assert.Equal(UserAdminService.OwnAccountError, ex.Message);
    }

    [Fact]
    public void ChangeRole_UnknownRole_IsRefused()
    {
        var anna = CreateUser("anna");

        var ex = Assert.Throws<BadRequestException>(() => _sut.ChangeRole(anna, "Boss", _adminId));
        Assert.Equal(UserAdminService.UnknownRoleError, ex.Message);
    }

    [Fact]
    public void ChangeRole_SecondActiveAccountant_IsRefused()
    {
        CreateUser("bogholder", UserRole.Accountant);
        var anna = CreateUser("anna");

        var ex = Assert.Throws<BadRequestException>(() => _sut.ChangeRole(anna, "Accountant", _adminId));
        Assert.Equal(UserAdminService.RoleTakenError, ex.Message);
    }

    [Fact]
    public void ChangeRole_DeactivatedAccountantDoesNotBlockANewOne()
    {
        var old = CreateUser("gammel", UserRole.Accountant);
        _sut.Deactivate(old, _adminId);
        var anna = CreateUser("anna");

        var result = _sut.ChangeRole(anna, "Accountant", _adminId);

        Assert.Equal(UserRole.Accountant, result.Role.Id);
    }

    [Fact]
    public void ChangeRole_SameRole_ChangesNothing()
    {
        var anna = CreateUser("anna");

        _sut.ChangeRole(anna, "User", _adminId);

        Assert.Empty(_db.ActivityLogs.ToList());
    }

    // SetSalary

    [Fact]
    public void SetSalary_AddsARowWithoutChangingOldOnes()
    {
        var anna = CreateUser("anna");
        _sut.SetSalary(anna, new SetSalaryDTO(new DateOnly(2026, 1, 1), 30000m), _adminId);

        _sut.SetSalary(anna, new SetSalaryDTO(new DateOnly(2026, 7, 1), 32000.555m), _adminId);

        var detail = _sut.GetUser(anna);
        Assert.Equal([32000.56m, 30000m], detail.Salaries.Select(s => s.MonthlySalary)); // newest first, rounded
        Assert.Equal(32000.56m, detail.User.MonthlySalary);
        Assert.Equal(2, _db.ActivityLogs.Count(l => l.Action == ActivityLogActions.SalaryChanged));
    }

    [Fact]
    public void SetSalary_NotAnEmployee_IsRefused()
    {
        var ex = Assert.Throws<BadRequestException>(() =>
            _sut.SetSalary(_adminId, new SetSalaryDTO(Today, 40000m), _adminId));
        Assert.Equal(UserAdminService.EmployeeOnlyError, ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1_000_001)]
    public void SetSalary_OutOfRange_IsRefused(decimal amount)
    {
        var anna = CreateUser("anna");

        var ex = Assert.Throws<BadRequestException>(() =>
            _sut.SetSalary(anna, new SetSalaryDTO(Today, amount), _adminId));
        Assert.Equal(UserAdminService.SalaryRangeError, ex.Message);
    }

    // Deactivate

    [Fact]
    public void Deactivate_KeepsTheUserAndHistory_AndLogsIt()
    {
        var anna = CreateUser("anna");
        AddHours(anna, new DateOnly(2026, 1, 1), 7.4m);

        var result = _sut.Deactivate(anna, _adminId);

        Assert.False(result.IsActive);
        Assert.False(_db.Users.Single(u => u.UserId == anna).IsActive);
        Assert.Equal(2, _db.WorkHours.Count(h => h.UserId == anna));   // the old schedule is still there
        Assert.Single(_db.ActivityLogs.Where(l => l.Action == ActivityLogActions.UserDeactivated));
    }

    [Fact]
    public void Deactivate_StopsHolidayEarningFromToday()
    {
        var anna = CreateUser("anna");
        AddHours(anna, new DateOnly(2026, 1, 1), 7.4m);
        var fullMonth = _holiday.EarnedHoursForMonth(anna, HolidayService.Weeks1To5, new DateOnly(2026, 11, 1));

        _sut.Deactivate(anna, _adminId);

        // November is untouched, December only counts the 15 days before today, January earns nothing
        Assert.Equal(fullMonth, _holiday.EarnedHoursForMonth(anna, HolidayService.Weeks1To5, new DateOnly(2026, 11, 1)));
        var december = _holiday.EarnedHoursForMonth(anna, HolidayService.Weeks1To5, new DateOnly(2026, 12, 1));
        Assert.True(december > 0 && december < fullMonth);
        Assert.Equal(0m, _holiday.EarnedHoursForMonth(anna, HolidayService.Weeks1To5, new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void Deactivate_RemovesSchedulesThatHaveNotStartedYet()
    {
        var anna = CreateUser("anna");
        AddHours(anna, new DateOnly(2026, 1, 1), 7.4m);
        AddHours(anna, new DateOnly(2027, 2, 1), 6m);

        _sut.Deactivate(anna, _adminId);

        Assert.DoesNotContain(_db.WorkHours.Where(h => h.UserId == anna).ToList(), h => h.ValidFrom > Today);
    }

    [Fact]
    public void Deactivate_OwnAccount_IsRefused()
    {
        var ex = Assert.Throws<BadRequestException>(() => _sut.Deactivate(_adminId, _adminId));
        Assert.Equal(UserAdminService.OwnAccountError, ex.Message);
    }

    [Fact]
    public void Deactivate_Twice_IsRefused()
    {
        var anna = CreateUser("anna");
        _sut.Deactivate(anna, _adminId);

        var ex = Assert.Throws<BadRequestException>(() => _sut.Deactivate(anna, _adminId));
        Assert.Equal(UserAdminService.AlreadyInactiveError, ex.Message);
    }

    [Fact]
    public void Deactivate_UnknownUser_IsNotFound()
    {
        Assert.Throws<NotFoundException>(() => _sut.Deactivate(Guid.NewGuid().ToString(), _adminId));
    }

    // Activate

    [Fact]
    public void Activate_MakesTheAccountActiveAgain()
    {
        var anna = CreateUser("anna");
        _sut.Deactivate(anna, _adminId);

        var result = _sut.Activate(anna, _adminId);

        Assert.True(result.IsActive);
        Assert.Single(_db.ActivityLogs.Where(l => l.Action == ActivityLogActions.UserActivated));
    }

    [Fact]
    public void Activate_WhenTheRoleIsTakenByAnotherActiveUser_IsRefused()
    {
        var old = CreateUser("gammel", UserRole.Accountant);
        _sut.Deactivate(old, _adminId);
        CreateUser("ny", UserRole.Accountant);

        var ex = Assert.Throws<BadRequestException>(() => _sut.Activate(old, _adminId));
        Assert.Equal(UserAdminService.RoleTakenError, ex.Message);
    }

    [Fact]
    public void Activate_AlreadyActive_IsRefused()
    {
        var anna = CreateUser("anna");

        var ex = Assert.Throws<BadRequestException>(() => _sut.Activate(anna, _adminId));
        Assert.Equal(UserAdminService.AlreadyActiveError, ex.Message);
    }

    // helpers

    private string CreateUser(string username, UserRole role = UserRole.User)
    {
        var userId = Guid.NewGuid().ToString();
        _db.Insert(new User { UserId = userId, Username = username, PasswordHash = "x", Role = role, IsActive = true });
        return userId;
    }

    private void AddHours(string userId, DateOnly validFrom, decimal perDay)
        => _holiday.AddWorkHours(new CreateWorkHourDTO(userId, validFrom, perDay, perDay, perDay, perDay, perDay, 0m, 0m));

    private static HolidayRuleSet RuleSet() => new()
    {
        Id = Guid.NewGuid(),
        ValidFrom = new DateOnly(2020, 9, 1),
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