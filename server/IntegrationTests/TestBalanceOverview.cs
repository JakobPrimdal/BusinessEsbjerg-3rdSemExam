using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using LinqToDB;
using Service;

namespace IntegrationTests;

// The accountant's overview: one row per employee with both ledgers for the chosen holiday year.
// "Now" is 15 November 2026, so the current holiday year is 2026/27.
public class TestBalanceOverview : IDisposable
{
    private readonly PendingRequestTestDatabase _test = new();

    public void Dispose() => _test.Dispose();

    // Earns holiday for every month from September 2025 to October 2026
    private string EmployeeWithEarnedHoliday(string username)
    {
        var userId = _test.CreateEmployee(username);
        for (var month = new DateOnly(2025, 9, 1); month <= new DateOnly(2026, 10, 1); month = month.AddMonths(1))
            _test.Holiday.AddMonthlyHoliday(userId, month);
        return userId;
    }

    // All hours on one account, straight from the database
    private (HolidayAccount Account, decimal Earned) AccountFrom(string userId, string holidayType, DateOnly earningStart)
    {
        var account = _test.Db.HolidayAccounts.Single(a =>
            a.UserId == userId && a.HolidayType == holidayType && a.EarningStart == earningStart);
        var earned = _test.Db.HolidayTransactions
            .Where(t => t.HolidayAccountId == account.Id && t.Type == HolidayService.EarnedType)
            .ToList()
            .Sum(t => t.Hours);
        return (account, earned);
    }

    [Fact]
    public void GetBalanceOverview_NoYear_UsesTheCurrentHolidayYear()
    {
        var result = _test.Holiday.GetBalanceOverview();

        Assert.Equal(2026, result.Year);
        Assert.Contains(2026, result.Years);
    }

    [Fact]
    public void GetBalanceOverview_OneRowPerEmployee_SortedByName_WithoutOtherRoles()
    {
        _test.CreateEmployee("bo");
        _test.CreateEmployee("anna");
        _test.Db.Insert(new User
        {
            UserId = Guid.NewGuid().ToString(),
            Username = "bogholder",
            PasswordHash = "not-used-here",
            Role = UserRole.Accountant,
            IsActive = true
        });

        var result = _test.Holiday.GetBalanceOverview(2025);

        Assert.Equal(["anna", "bo"], result.Employees.Select(e => e.Username));
    }

    [Fact]
    public void GetBalanceOverview_ChosenYear_ShowsBothLedgersEarnedThatYear()
    {
        var anna = EmployeeWithEarnedHoliday("anna");
        var weeks1To5 = AccountFrom(anna, HolidayService.Weeks1To5, new DateOnly(2025, 9, 1));
        var week6 = AccountFrom(anna, HolidayService.Week6, new DateOnly(2025, 1, 1));

        var row = Assert.Single(_test.Holiday.GetBalanceOverview(2025).Employees);

        Assert.True(weeks1To5.Earned > 0);
        Assert.True(week6.Earned > 0);
        Assert.Equal(weeks1To5.Earned, row.Weeks1To5.EarnedHours);
        Assert.Equal(week6.Earned, row.Week6.EarnedHours);
    }

    [Fact]
    public void GetBalanceOverview_DifferentYears_ShowDifferentAccounts()
    {
        var anna = EmployeeWithEarnedHoliday("anna");
        var year2026 = AccountFrom(anna, HolidayService.Weeks1To5, new DateOnly(2026, 9, 1));

        var row = Assert.Single(_test.Holiday.GetBalanceOverview(2026).Employees);

        Assert.Equal(year2026.Earned, row.Weeks1To5.EarnedHours); // only September and October 2026
        Assert.NotEqual(Assert.Single(_test.Holiday.GetBalanceOverview(2025).Employees).Weeks1To5.EarnedHours,
            row.Weeks1To5.EarnedHours);
    }

    [Fact]
    public void GetBalanceOverview_ApprovedHoliday_IsSubtractedFromHoursLeft()
    {
        var anna = EmployeeWithEarnedHoliday("anna");
        var (account, earned) = AccountFrom(anna, HolidayService.Weeks1To5, new DateOnly(2025, 9, 1));
        _test.Db.Insert(new HolidayTransaction
        {
            Id = Guid.NewGuid(),
            HolidayAccountId = account.Id,
            UserId = anna,
            Type = "usage",
            Hours = -37m,
            TransactionDate = new DateOnly(2026, 7, 6),
            CreatedAt = DateTime.UtcNow
        });

        var row = Assert.Single(_test.Holiday.GetBalanceOverview(2025).Employees);

        Assert.Equal(earned, row.Weeks1To5.EarnedHours);
        Assert.Equal(earned - 37m, row.Weeks1To5.HoursLeft);
    }

    [Fact]
    public void GetBalanceOverview_EmployeeWithoutHoliday_GetsARowWithZero()
    {
        _test.CreateEmployee("ny");

        var row = Assert.Single(_test.Holiday.GetBalanceOverview(2025).Employees);

        Assert.Equal(0m, row.Weeks1To5.EarnedHours);
        Assert.Equal(0m, row.Weeks1To5.HoursLeft);
        Assert.Equal(0m, row.Week6.HoursLeft);
    }

    [Fact]
    public void GetBalanceOverview_DeactivatedEmployee_IsStillShown()
    {
        var anna = EmployeeWithEarnedHoliday("anna");
        _test.Deactivate(anna);

        var row = Assert.Single(_test.Holiday.GetBalanceOverview(2025).Employees);

        Assert.False(row.IsActive);
        Assert.True(row.Weeks1To5.HoursLeft > 0);
    }

    [Fact]
    public void GetBalanceOverview_Years_ListsEveryYearWithHoliday_NewestFirst()
    {
        EmployeeWithEarnedHoliday("anna");

        var result = _test.Holiday.GetBalanceOverview();

        Assert.Equal([2026, 2025], result.Years);
    }
}
