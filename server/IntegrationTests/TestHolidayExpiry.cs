using Infrastructure.Entities;

namespace IntegrationTests;

// Holiday that is not used before the end of its usage period expires (the monthly job)
public class TestHolidayExpiry : IDisposable
{
    private readonly PendingRequestTestDatabase _test = new();

    public void Dispose() => _test.Dispose();

    [Fact]
    public void ExpireUnusedHoliday_UsagePeriodEnded_HoursExpire_AndAccountCloses()
    {
        // September 2025 is earned into the account that can be used until 31 December 2026
        var anna = _test.CreateEmployee("anna");
        _test.Holiday.AddMonthlyHoliday(anna, new DateOnly(2025, 9, 1));
        var dayAfterEnd = new DateOnly(2027, 1, 5);

        var closed = _test.Holiday.ExpireUnusedHoliday(dayAfterEnd);

        var ended = _test.Db.HolidayAccounts.Where(a => a.UserId == anna && a.UsageEnd < dayAfterEnd).ToList();
        Assert.NotEmpty(ended);
        Assert.Equal(ended.Count, closed);
        foreach (var account in ended)
        {
            var lines = _test.Db.HolidayTransactions.Where(t => t.HolidayAccountId == account.Id).ToList();
            Assert.Equal(HolidayAccountStatus.Closed, account.Status);
            Assert.True(lines.Where(t => t.Hours > 0).Sum(t => t.Hours) > 0); // holiday was earned
            Assert.Equal(0m, lines.Sum(t => t.Hours));                        // and is now expired
        }
        // accounts that can still be used stay open
        Assert.All(_test.Db.HolidayAccounts.Where(a => a.UserId == anna && a.UsageEnd >= dayAfterEnd).ToList(),
            a => Assert.Equal(HolidayAccountStatus.Open, a.Status));
    }
}