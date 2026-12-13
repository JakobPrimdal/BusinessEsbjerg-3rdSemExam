using Infrastructure.Entities;
using LinqToDB;
using Service;
using Service.Exceptions;

namespace IntegrationTests;

// The accountant approves or denies a pending holiday request
public class TestHolidayDecisionService : IDisposable
{
    private readonly PendingRequestTestDatabase _test = new();
    private const string AccountantId = "accountant-1";
    private static readonly DateTime SentAt = new(2026, 11, 10, 9, 0, 0, DateTimeKind.Utc);

    public void Dispose() => _test.Dispose();

    [Fact]
    public void Approve_ValidRequest_StatusApproved_AndHoursAreUsed()
    {
        var anna = _test.CreateEmployee("anna");
        var request = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), SentAt);

        _test.Decisions.Approve(request.Id, AccountantId);

        var saved = _test.Db.HolidayRequests.Single(r => r.Id == request.Id);
        Assert.Equal(HolidayRequestStatus.Approved, saved.Status);
        Assert.Equal(AccountantId, saved.DecidedBy);
        Assert.Equal(-request.Hours, LedgerHours(request.Id));
    }

    [Fact]
    public void Approve_OverDebtLimit_IsRefused_AndNothingIsSaved()
    {
        // About 16 weeks of holiday: far more than the balance plus one week of debt
        var anna = _test.CreateEmployee("anna");
        var request = _test.AddRequest(anna, new DateOnly(2026, 12, 7), new DateOnly(2027, 3, 26), SentAt);

        var ex = Assert.Throws<BadRequestException>(() => _test.Decisions.Approve(request.Id, AccountantId));

        Assert.Equal(HolidayRequestService.DebtLimitError, ex.Message);
        Assert.Equal(HolidayRequestStatus.Pending, _test.Db.HolidayRequests.Single(r => r.Id == request.Id).Status);
        Assert.Equal(0m, LedgerHours(request.Id));
    }

    [Fact]
    public void Deny_WithReason_StatusDenied_AndNoHoursAreUsed()
    {
        var anna = _test.CreateEmployee("anna");
        var request = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), SentAt);

        _test.Decisions.Deny(request.Id, AccountantId, "  Travl periode  ");

        var saved = _test.Db.HolidayRequests.Single(r => r.Id == request.Id);
        Assert.Equal(HolidayRequestStatus.Denied, saved.Status);
        Assert.Equal("Travl periode", saved.DecisionReason);
        Assert.Equal(0m, LedgerHours(request.Id));
    }
    [Fact]
    public void Approve_NoActiveRuleSet_IsRefused_AndNothingIsSaved()
    {
        var anna = _test.CreateEmployee("anna");
        var request = _test.AddRequest(anna, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1), SentAt);
        _test.Db.HolidayRuleSets.Set(r => r.IsActive, false).Update();

        var ex = Assert.Throws<BadRequestException>(() => _test.Decisions.Approve(request.Id, AccountantId));

        Assert.Equal(HolidayService.NoRuleSetError, ex.Message);
        Assert.Equal(HolidayRequestStatus.Pending, _test.Db.HolidayRequests.Single(r => r.Id == request.Id).Status);
        Assert.Equal(0m, LedgerHours(request.Id));
    }

    [Fact]
    public void AddMonthlyHoliday_NoActiveRuleSet_ThrowsBadRequest()
    {
        var anna = _test.CreateEmployee("anna");
        _test.Db.HolidayRuleSets.Set(r => r.IsActive, false).Update();

        var ex = Assert.Throws<BadRequestException>(() => _test.Holiday.AddMonthlyHoliday(anna, new DateOnly(2026, 10, 1)));

        Assert.Equal(HolidayService.NoRuleSetError, ex.Message);
    }

    // Sum of the ledger lines written for one request (usage lines are negative)
    private decimal LedgerHours(Guid requestId)
        => _test.Db.HolidayTransactions.Where(t => t.HolidayRequestId == requestId).Select(t => t.Hours).ToList().Sum();
}