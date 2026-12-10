using Infrastructure.Entities;
using Service;
using Service.Exceptions;

namespace IntegrationTests;

// An employee cancels holiday. Approved holiday needs the accountant's approval, and then the hours go back.
public class TestHolidayCancellationService : IDisposable
{
    private readonly PendingRequestTestDatabase _test = new();
    private readonly HolidayCancellationService _cancellations;
    private const string AccountantId = "accountant-1";
    private static readonly DateTime SentAt = new(2026, 11, 10, 9, 0, 0, DateTimeKind.Utc);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    public TestHolidayCancellationService()
    {
        var clock = new FixedClock(PendingRequestTestDatabase.Now);
        _cancellations = new HolidayCancellationService(_test.Db, _test.Holiday, clock, new ActivityLogService(_test.Db, clock));
    }

    public void Dispose() => _test.Dispose();

    [Fact]
    public void Cancel_OtherEmployeesRequest_ThrowsNotFound_AndNothingChanges()
    {
        var anna = _test.CreateEmployee("anna");
        var bob = _test.CreateEmployee("bob");
        var annasRequest = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), SentAt);

        Assert.Throws<NotFoundException>(() => _cancellations.Cancel(bob, annasRequest.Id));

        Assert.Equal(HolidayRequestStatus.Pending, _test.Db.HolidayRequests.Single(r => r.Id == annasRequest.Id).Status);
    }

    [Fact]
    public void ApproveCancellation_ApprovedHoliday_GivesTheHoursBack()
    {
        var anna = _test.CreateEmployee("anna");
        var request = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), SentAt);
        _test.Decisions.Approve(request.Id, AccountantId);
        _cancellations.Cancel(anna, request.Id);

        var result = _cancellations.ApproveCancellation(request.Id, AccountantId);

        Assert.Equal(request.Hours, result.HoursReturned);
        Assert.Equal(HolidayRequestStatus.Cancelled, _test.Db.HolidayRequests.Single(r => r.Id == request.Id).Status);
        Assert.Equal(0m, LedgerHours(request.Id));
    }

    [Fact]
    public void RecordReversal_CalledTwice_SecondTimeGivesNothingBack()
    {
        // both a cancellation and an employee leaving can reverse the same holiday
        var anna = _test.CreateEmployee("anna");
        var request = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), SentAt);
        _test.Decisions.Approve(request.Id, AccountantId);

        var first = _test.Holiday.RecordReversal(request, AccountantId);
        var second = _test.Holiday.RecordReversal(request, AccountantId);

        Assert.Equal(request.Hours, first);
        Assert.Equal(0m, second);
        Assert.Equal(0m, LedgerHours(request.Id));
    }

    private decimal LedgerHours(Guid requestId)
        => _test.Db.HolidayTransactions.Where(t => t.HolidayRequestId == requestId).Select(t => t.Hours).ToList().Sum();
}