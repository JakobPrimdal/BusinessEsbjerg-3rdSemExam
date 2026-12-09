using Infrastructure.Entities;
using Service;
using Service.Exceptions;

namespace IntegrationTests;

// An admin can deactivate an employee who still has requests waiting.
// The accountant must see why, and may only deny them.
public class TestDeactivatedEmployeeRequests : IDisposable
{
    private readonly PendingRequestTestDatabase _test = new();
    private const string AccountantId = "accountant-1";

    public void Dispose() => _test.Dispose();

    [Fact]
    public void GetPending_DeactivatedEmployee_IsStillListed_WithTheProblem()
    {
        var anna = _test.CreateEmployee("anna");
        _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), SentAt);
        _test.Deactivate(anna);

        var row = Assert.Single(_test.Decisions.GetPending());

        Assert.Equal(HolidayDecisionService.InactiveEmployeeError, row.Problem);
    }

    [Fact]
    public void Approve_DeactivatedEmployee_IsRefused_AndTheRequestStaysPending()
    {
        var anna = _test.CreateEmployee("anna");
        var request = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), SentAt);
        _test.Deactivate(anna);

        var ex = Assert.Throws<BadRequestException>(() => _test.Decisions.Approve(request.Id, AccountantId));

        Assert.Equal(HolidayDecisionService.InactiveEmployeeError, ex.Message);
        Assert.Equal(HolidayRequestStatus.Pending, _test.Db.HolidayRequests.Single(r => r.Id == request.Id).Status);
    }

    [Fact]
    public void Deny_DeactivatedEmployee_IsAllowed()
    {
        var anna = _test.CreateEmployee("anna");
        var request = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), SentAt);
        _test.Deactivate(anna);

        var result = _test.Decisions.Deny(request.Id, AccountantId, "Medarbejderen er stoppet");

        Assert.Equal(HolidayRequestStatus.Denied, result.Status);
        Assert.Empty(_test.Decisions.GetPending());
    }

    [Fact]
    public void Approve_ActiveEmployee_StillWorks()
    {
        var anna = _test.CreateEmployee("anna");
        var request = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), SentAt);

        var result = _test.Decisions.Approve(request.Id, AccountantId);

        Assert.Equal(HolidayRequestStatus.Approved, result.Status);
    }

    private static readonly DateTime SentAt = new(2026, 11, 10, 9, 0, 0, DateTimeKind.Utc);
}