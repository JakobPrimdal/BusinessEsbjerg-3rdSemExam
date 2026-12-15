using Infrastructure.Entities;
using Service;
using Service.Exceptions;

namespace IntegrationTests;

public class TestHolidayCalendarService : IDisposable
{
    private readonly PendingRequestTestDatabase _test = new();
    private readonly HolidayCalendarService _calendar;
    private static readonly DateTime SentAt = new(2026, 11, 10, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly From = new(2027, 2, 1);
    private static readonly DateOnly To = new(2027, 2, 28);

    public TestHolidayCalendarService() => _calendar = new HolidayCalendarService(_test.Db);

    public void Dispose() => _test.Dispose();

    [Fact]
    public void GetCalendar_ShowsColleaguesApprovedHoliday_AndMarksMine()
    {
        var anna = _test.CreateEmployee("anna");
        var bo = _test.CreateEmployee("bo");
        _test.AddRequest(anna, new DateOnly(2027, 2, 8), new DateOnly(2027, 2, 12), SentAt, HolidayRequestStatus.Approved);
        _test.AddRequest(bo, new DateOnly(2027, 2, 15), new DateOnly(2027, 2, 15), SentAt, HolidayRequestStatus.Approved);

        var result = _calendar.GetCalendar(anna, From, To);

        Assert.Equal(2, result.Count);
        Assert.True(result.Single(e => e.Username == "anna").IsMine);
        Assert.False(result.Single(e => e.Username == "bo").IsMine);
    }

    [Fact]
    public void GetCalendar_PendingIsOnlyShownToItsOwner_DeniedIsNeverShown()
    {
        var anna = _test.CreateEmployee("anna");
        var bo = _test.CreateEmployee("bo");
        _test.AddRequest(anna, new DateOnly(2027, 2, 8), new DateOnly(2027, 2, 8), SentAt);  // pending
        _test.AddRequest(bo, new DateOnly(2027, 2, 9), new DateOnly(2027, 2, 9), SentAt);    // pending
        _test.AddRequest(bo, new DateOnly(2027, 2, 10), new DateOnly(2027, 2, 10), SentAt, HolidayRequestStatus.Denied);

        var result = _calendar.GetCalendar(anna, From, To);

        var entry = Assert.Single(result);
        Assert.Equal("anna", entry.Username);
        Assert.Equal(HolidayRequestStatus.Pending, entry.Status);
    }

    [Fact]
    public void GetCalendar_IncludesHolidayOverlappingTheStart_AndSkipsInactiveEmployees()
    {
        var anna = _test.CreateEmployee("anna");
        var bo = _test.CreateEmployee("bo");
        _test.AddRequest(anna, new DateOnly(2027, 1, 25), new DateOnly(2027, 2, 2), SentAt, HolidayRequestStatus.Approved); // starts before
        _test.AddRequest(anna, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 5), SentAt, HolidayRequestStatus.Approved);  // after the month
        _test.AddRequest(bo, new DateOnly(2027, 2, 15), new DateOnly(2027, 2, 15), SentAt, HolidayRequestStatus.Approved);
        _test.Deactivate(bo);

        var result = _calendar.GetCalendar(anna, From, To);

        var entry = Assert.Single(result);
        Assert.Equal(new DateOnly(2027, 1, 25), entry.StartDate);
    }

    [Fact]
    public void GetCalendar_EndBeforeStart_ThrowsBadRequest()
    {
        var ex = Assert.Throws<BadRequestException>(() => _calendar.GetCalendar("anyone", To, From));

        Assert.Equal(HolidayCalendarService.InvalidRangeError, ex.Message);
    }
}