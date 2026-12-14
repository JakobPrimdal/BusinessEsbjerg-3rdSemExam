using Infrastructure.Entities;
using Service;

namespace IntegrationTests;

// admin registers that an employee leaves the company
public class TestEmployeeLeaveService : IDisposable
{
    private readonly PendingRequestTestDatabase _test = new();
    private readonly EmployeeLeaveService _leave;
    private const string AdminId = "admin-1";
    private const string AccountantId = "accountant-1";
    private static readonly DateTime SentAt = new(2026, 11, 10, 9, 0, 0, DateTimeKind.Utc);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    public TestEmployeeLeaveService()
    {
        var clock = new FixedClock(PendingRequestTestDatabase.Now);
        _leave = new EmployeeLeaveService(_test.Db, _test.Holiday, new ActivityLogService(_test.Db, clock), clock);
    }

    public void Dispose() => _test.Dispose();

    [Fact]
    public void RegisterLeave_CancelsHolidayAfterLastDay_ClosesAccounts_AndDeactivatesUser()
    {
        var anna = _test.CreateEmployee("anna");
        var before = _test.AddRequest(anna, new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 14), SentAt);
        var after = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), SentAt);
        _test.Decisions.Approve(before.Id, AccountantId);
        _test.Decisions.Approve(after.Id, AccountantId);
        var pending = _test.AddRequest(anna, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 1), SentAt);

        var result = _leave.RegisterLeave(anna, new DateOnly(2026, 12, 31), AdminId);

        Assert.Equal(2, result.CancelledRequests);
        Assert.Equal(HolidayRequestStatus.Approved, StatusOf(before.Id));
        Assert.Equal(HolidayRequestStatus.Cancelled, StatusOf(after.Id));
        Assert.Equal(HolidayRequestStatus.Cancelled, StatusOf(pending.Id));
        // the cancelled approved holiday is given back in the ledger
        Assert.Equal(0m, _test.Db.HolidayTransactions.Where(t => t.HolidayRequestId == after.Id).Select(t => t.Hours).ToList().Sum());
        Assert.False(_test.Db.HolidayAccounts.Any(a => a.UserId == anna && a.Status == HolidayAccountStatus.Open));
        Assert.False(_test.Db.Users.Single(u => u.UserId == anna).IsActive);
    }

    private string StatusOf(Guid requestId) => _test.Db.HolidayRequests.Single(r => r.Id == requestId).Status;
}