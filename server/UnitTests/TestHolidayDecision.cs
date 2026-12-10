using Infrastructure.Entities;
using Service;
using Service.Exceptions;

namespace UnitTests;

// The two small rules behind approving, denying and cancelling holiday
public class TestHolidayDecision
{
    private static readonly DateOnly Today = new(2026, 11, 15);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateReason_MissingReason_Throws(string? reason)
    {
        var ex = Assert.Throws<BadRequestException>(() => HolidayDecisionService.ValidateReason(reason));

        Assert.Equal(HolidayDecisionService.ReasonRequiredError, ex.Message);
    }

    [Fact]
    public void ValidateReason_TooLong_Throws()
    {
        var reason = new string('a', HolidayDecisionService.MaxReasonLength + 1);

        var ex = Assert.Throws<BadRequestException>(() => HolidayDecisionService.ValidateReason(reason));

        Assert.Equal(HolidayDecisionService.ReasonTooLongError, ex.Message);
    }

    [Fact]
    public void ValidateReason_ValidReason_ReturnsItWithoutExtraSpaces()
    {
        Assert.Equal("Travl periode", HolidayDecisionService.ValidateReason("  Travl periode  "));
    }

    [Theory]
    [InlineData(HolidayRequestStatus.Pending, 10, true)]
    [InlineData(HolidayRequestStatus.Approved, 10, true)]
    [InlineData(HolidayRequestStatus.Approved, 0, false)]
    [InlineData(HolidayRequestStatus.Approved, -3, false)]
    [InlineData(HolidayRequestStatus.Denied, 10, false)]
    [InlineData(HolidayRequestStatus.CancellationRequested, 10, false)]
    public void CanCancel_DependsOnStatusAndStartDate(string status, int daysUntilStart, bool expected)
    {
        var request = new HolidayRequest { Status = status, StartDate = Today.AddDays(daysUntilStart) };

        Assert.Equal(expected, HolidayCancellationService.CanCancel(request, Today));
    }
}