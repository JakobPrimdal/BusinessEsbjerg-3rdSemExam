using Infrastructure.Entities;
using Service;

namespace IntegrationTests;

// The accountants list of pending holiday requests, whats in it, the order, and what each row shows
public class TestPendingRequestList : IDisposable
{
    private readonly PendingRequestTestDatabase _test = new();

    public void Dispose() => _test.Dispose();

    [Fact]
    public void GetPending_OnlyPendingRequestsAreListed()
    {
        var anna = _test.CreateEmployee("anna");
        var pending = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), At(1));
        _test.AddRequest(anna, new DateOnly(2027, 2, 8), new DateOnly(2027, 2, 8), At(2), HolidayRequestStatus.Approved);
        _test.AddRequest(anna, new DateOnly(2027, 2, 15), new DateOnly(2027, 2, 15), At(3), HolidayRequestStatus.Denied);
        _test.AddRequest(anna, new DateOnly(2027, 2, 22), new DateOnly(2027, 2, 22), At(4), HolidayRequestStatus.Withdrawn);

        var result = _test.Decisions.GetPending();

        Assert.Equal(pending.Id, Assert.Single(result).Id);
    }

    [Fact]
    public void GetPending_OldestRequestFirst()
    {
        var anna = _test.CreateEmployee("anna");
        var bo = _test.CreateEmployee("bo");
        // Sent in this order: bo, anna, bo. The holiday dates are in a different order on purpose.
        var first = _test.AddRequest(bo, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 1), At(1));
        var second = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), At(2));
        var third = _test.AddRequest(bo, new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 11), At(3));

        var result = _test.Decisions.GetPending();

        Assert.Equal([first.Id, second.Id, third.Id], result.Select(r => r.Id));
    }

    [Fact]
    public void GetPending_ShowsEmployeeDatesTypeAndHours()
    {
        var anna = _test.CreateEmployee("anna");
        _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 3), At(1));

        var row = Assert.Single(_test.Decisions.GetPending());

        Assert.Equal("anna", row.Username);
        Assert.Equal(new DateOnly(2027, 2, 1), row.StartDate);
        Assert.Equal(new DateOnly(2027, 2, 3), row.EndDate);
        Assert.Equal(HolidayService.Weeks1To5, row.HolidayType);
        Assert.Equal(22.2m, row.Hours);   // 3 working days of 7.4 hours
    }

    [Fact]
    public void GetPending_BalanceAfterIsTheBalanceMinusTheHours()
    {
        var anna = _test.CreateEmployee("anna");
        _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 2), At(1));

        var row = Assert.Single(_test.Decisions.GetPending());

        Assert.True(row.BalanceBefore > 0);
        Assert.Equal(row.BalanceBefore - row.Hours, row.BalanceAfter);
        Assert.Null(row.Problem);
    }

    [Fact]
    public void GetPending_EarlierPendingRequestOfTheSameEmployeeIsCounted()
    {
        var anna = _test.CreateEmployee("anna");
        var later = _test.AddRequest(anna, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 1), At(2));
        var balanceAlone = Assert.Single(_test.Decisions.GetPending()).BalanceBefore;

        // A request for earlier dates, still waiting: if both are approved, it is used first
        var earlier = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 2), At(1));

        var row = _test.Decisions.GetPending().Single(r => r.Id == later.Id);
        Assert.Equal(balanceAlone - earlier.Hours, row.BalanceBefore);
        Assert.Equal(row.BalanceBefore - row.Hours, row.BalanceAfter);
    }

    [Fact]
    public void GetPending_NothingWaiting_IsAnEmptyList()
    {
        _test.CreateEmployee("anna");

        Assert.Empty(_test.Decisions.GetPending());
    }

    // A time some hours before "now", so the order of the requests is clear
    private static DateTime At(int hour) => new(2026, 11, 10, hour, 0, 0, DateTimeKind.Utc);
}