using Infrastructure.Entities;
using LinqToDB;
using Service;
using Service.DTOs;

namespace IntegrationTests;

// The employee's balance says when each account expires and warns when hours must be used soon.
// "Now" is 15 November 2026, so holiday year 2025/26 (weeks 1-5) runs out on 31 December 2026, in 46 days.
public class TestHolidayExpiryWarning : IDisposable
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(PendingRequestTestDatabase.Now.UtcDateTime);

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

    private HolidayAccount Account(string userId, string holidayType, DateOnly usageEnd)
        => _test.Db.HolidayAccounts.Single(a => a.UserId == userId && a.HolidayType == holidayType && a.UsageEnd == usageEnd);

    [Fact]
    public void GetBalance_EveryAccount_HasDaysUntilItsLastDay()
    {
        var anna = EmployeeWithEarnedHoliday("anna");

        var accounts = _test.Holiday.GetBalance(anna).Accounts;

        Assert.NotEmpty(accounts);
        Assert.All(accounts, a => Assert.Equal(a.UsageEnd.DayNumber - Today.DayNumber, a.DaysUntilExpiry));
    }

    [Fact]
    public void GetBalance_HoursLeftOnAccountEndingIn46Days_ExpiresSoon()
    {
        var anna = EmployeeWithEarnedHoliday("anna");

        var account = _test.Holiday.GetBalance(anna).Accounts
            .Single(a => a.HolidayType == HolidayService.Weeks1To5 && a.UsageEnd == new DateOnly(2026, 12, 31));

        Assert.True(account.BalanceHours > 0);
        Assert.Equal(46, account.DaysUntilExpiry);
        Assert.True(account.ExpiresSoon);
    }

    [Fact]
    public void GetBalance_AccountsEndingLaterThanThreeMonths_DoNotExpireSoon()
    {
        var anna = EmployeeWithEarnedHoliday("anna");

        var later = _test.Holiday.GetBalance(anna).Accounts
            .Where(a => a.UsageEnd > Today.AddMonths(HolidayService.ExpiryWarningMonths))
            .ToList();

        Assert.NotEmpty(later); // 2026/27 (31 Dec 2027) and week 6 (30 April 2027 and 2028)
        Assert.All(later, a => Assert.False(a.ExpiresSoon));
    }

    [Fact]
    public void GetBalance_AllHoursUsed_DoesNotExpireSoon()
    {
        var anna = EmployeeWithEarnedHoliday("anna");
        var account = Account(anna, HolidayService.Weeks1To5, new DateOnly(2026, 12, 31));
        var hours = _test.Db.HolidayTransactions.Where(t => t.HolidayAccountId == account.Id).Sum(t => t.Hours);
        _test.Db.Insert(new HolidayTransaction
        {
            Id = Guid.NewGuid(),
            HolidayAccountId = account.Id,
            UserId = anna,
            Type = "usage",
            Hours = -hours,
            TransactionDate = Today,
            CreatedAt = DateTime.UtcNow
        });

        var result = _test.Holiday.GetBalance(anna).Accounts.Single(a => a.Id == account.Id);

        Assert.Equal(0m, result.BalanceHours);
        Assert.False(result.ExpiresSoon);
    }

    [Fact]
    public void GetExpiringHoliday_ListsTheSameAccountsAsTheEmployeeSees()
    {
        var anna = EmployeeWithEarnedHoliday("anna");

        var employeeSees = _test.Holiday.GetBalance(anna).Accounts.Where(a => a.ExpiresSoon).ToList();
        var accountantSees = _test.Holiday.GetExpiringHoliday();

        var expected = Assert.Single(employeeSees);
        var row = Assert.Single(accountantSees);
        Assert.Equal("anna", row.Username);
        Assert.Equal(expected.UsageEnd, row.Deadline);
        Assert.Equal(expected.BalanceHours, row.HoursLeft);
        Assert.Equal(expected.DaysUntilExpiry, row.DaysLeft);
    }

    [Fact]
    public void GetExpiringHoliday_LaterScheduleChange_IsNotCountedYet_SameAsBalance()
    {
        // From Monday 23 November she works half time, which converts her remaining hours from that day
        var anna = EmployeeWithEarnedHoliday("anna");
        var halfDay = WorkScheduleHelper.WorkDay(3.7m);
        _test.Holiday.ChangeWorkHours(new CreateWorkHourDTO(anna, new DateOnly(2026, 11, 23), halfDay, halfDay, halfDay, halfDay, halfDay));

        Assert.Contains(_test.Db.HolidayTransactions.ToList(),
            t => t.UserId == anna && t.Type == HolidayService.AdjustmentType && t.TransactionDate > Today);

        var balance = _test.Holiday.GetBalance(anna).Accounts.Single(a => a.ExpiresSoon);
        var row = Assert.Single(_test.Holiday.GetExpiringHoliday());

        Assert.Equal(balance.BalanceHours, row.HoursLeft);
    }
}
