using Infrastructure.Entities;
using Service;

namespace UnitTests;

// When must an employee be warned that holiday is about to expire?
// Rule: the account is open, still has hours, and the last day to use them is within the next 3 months.
public class TestHolidayExpiresSoon
{
    private static readonly DateOnly Today = new(2026, 11, 15);

    [Theory]
    [InlineData(2026, 11, 15, true)]  // the last day is today
    [InlineData(2026, 12, 31, true)]  // weeks 1-5 run out on 31 December
    [InlineData(2027, 2, 15, true)]   // exactly 3 months ahead
    [InlineData(2027, 2, 16, false)]  // one day too far ahead
    [InlineData(2026, 11, 14, false)] // already expired yesterday
    public void ExpiresSoon_DependsOnHowCloseTheLastDayIs(int year, int month, int day, bool expected)
    {
        var result = HolidayService.ExpiresSoon(HolidayAccountStatus.Open, new DateOnly(year, month, day), 22.2m, Today);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(0)]   // everything is used
    [InlineData(-7.4)] // holiday taken in advance
    public void ExpiresSoon_NoHoursLeft_ReturnsFalse(decimal hoursLeft)
    {
        var result = HolidayService.ExpiresSoon(HolidayAccountStatus.Open, new DateOnly(2026, 12, 31), hoursLeft, Today);

        Assert.False(result);
    }

    [Fact]
    public void ExpiresSoon_ClosedAccount_ReturnsFalse()
    {
        var result = HolidayService.ExpiresSoon(HolidayAccountStatus.Closed, new DateOnly(2026, 12, 31), 22.2m, Today);

        Assert.False(result);
    }
}
