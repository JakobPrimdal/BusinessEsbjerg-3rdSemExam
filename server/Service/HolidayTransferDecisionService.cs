using Infrastructure;
using Infrastructure.Entities;
using LinqToDB;
using Service.DTOs;
using Service.Exceptions;
using Service.Interfaces;

namespace Service;

public class HolidayTransferDecisionService(HolidayDb db, IHolidayTransferService transferService, TimeProvider clock, IActivityLogService activityLog) : IHolidayTransferDecisionService
{
    private const int MaxReasonLength = 500;
    private const string TransferOutType = "transfer_out";
    private const string TransferInType = "transfer_in";
    
    public List<PendingHolidayTransferRequestDTO> GetPendingRequests()
    {
        var rows =
            (from request in db.HolidayTransferRequests
             join account in db.HolidayAccounts
                 on request.SourceHolidayAccountId equals account.Id
             join user in db.Users
                 on request.UserId equals user.UserId
             where request.Status == HolidayTransferRequestStatus.Pending
             orderby request.CreatedAt
             select new
             {
                 Request = request,
                 Account = account,
                 user.Username
             })
            .ToList();

        return rows
            .Select(row => new PendingHolidayTransferRequestDTO(
                row.Request.Id,
                row.Request.UserId,
                row.Username,
                row.Account.HolidayType,
                row.Request.SourceHolidayAccountId,
                row.Request.Hours,
                row.Request.AgreementDate,
                row.Request.WrittenAgreementReference,
                row.Account.TransferDeadline,
                row.Request.CreatedAt))
            .ToList();
    }


    // Approves a transfer request and writes both ledger entries
    public HolidayTransferDecisionDTO Approve(
        Guid requestId,
        string accountantId)
    {
        if (string.IsNullOrWhiteSpace(accountantId))
            throw new BadRequestException("The accountant could not be identified");

        using var transaction = db.BeginTransaction();

        var request = FindPending(requestId);

        var sourceAccount = db.HolidayAccounts.FirstOrDefault(a =>
            a.Id == request.SourceHolidayAccountId)
            ?? throw new NotFoundException("The holiday account was not found or does not belong to the employee");

        // Revalidate balance, deadline, rule set and maximum transfer days before final approvement
        transferService.ValidateForDecision(request, sourceAccount);

        var targetAccount = GetOrCreateTargetAccount(sourceAccount);

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var now = clock.GetUtcNow().UtcDateTime;

        // Only one accountant can decide a pending request
        var updated = db.HolidayTransferRequests
            .Where(r =>
                r.Id == request.Id &&
                r.Status == HolidayTransferRequestStatus.Pending)
            .Set(r => r.Status, HolidayTransferRequestStatus.Approved)
            .Set(r => r.TargetHolidayAccountId, targetAccount.Id)
            .Set(r => r.DecidedBy, accountantId)
            .Set(r => r.DecidedAt, now)
            .Set(r => r.DecisionReason, (string?)null)
            .Update();

        if (updated == 0)
            throw new BadRequestException("Only pending holiday transfer requests can be approved or denied");

        // Deduct the transferred hours from the source account
        db.Insert(new HolidayTransaction
        {
            Id = Guid.NewGuid(),
            HolidayAccountId = sourceAccount.Id,
            UserId = request.UserId,
            Type = TransferOutType,
            Hours = -request.Hours,
            TransactionDate = today,
            Reason = $"Holiday transfer out; request {request.Id}",
            CreatedBy = accountantId,
            CreatedAt = now
        });

        // Add the transferred hours to the next period's account
        db.Insert(new HolidayTransaction
        {
            Id = Guid.NewGuid(),
            HolidayAccountId = targetAccount.Id,
            UserId = request.UserId,
            Type = TransferInType,
            Hours = request.Hours,
            TransactionDate = today,
            RuleValidFrom = GetTargetRuleSet(targetAccount.EarningStart).ValidFrom,
            Reason = $"Holiday transfer in; request {request.Id}",
            CreatedBy = accountantId,
            CreatedAt = now
        });

        activityLog.Log(accountantId, ActivityLogActions.TransferApproved, $"Godkendte overførsel af {request.Hours:0.##} timer for {UsernameOf(request.UserId)} til perioden fra {targetAccount.EarningStart:dd.MM.yyyy}");

        transaction.Commit();

        return new HolidayTransferDecisionDTO(
            request.Id,
            HolidayTransferRequestStatus.Approved,
            accountantId,
            now,
            null);
    }


    public HolidayTransferDecisionDTO DenyPendingRequest(Guid requestId, string accountantId, string? reason)
    {
        if (string.IsNullOrWhiteSpace(accountantId))
            throw new BadRequestException("The accountant could not be identified");

        var validReason = ValidateReason(reason);

        using var transaction = db.BeginTransaction();

        var request = FindPending(requestId);

        var now = clock.GetUtcNow().UtcDateTime;

        var updated = db.HolidayTransferRequests
            .Where(r =>
                r.Id == request.Id &&
                r.Status == HolidayTransferRequestStatus.Pending)
            .Set(r => r.Status, HolidayTransferRequestStatus.Denied)
            .Set(r => r.DecidedBy, accountantId)
            .Set(r => r.DecidedAt, now)
            .Set(r => r.DecisionReason, validReason)
            .Update();

        if (updated == 0)
            throw new BadRequestException("Only pending holiday transfer requests can be approved or denied");

        activityLog.Log(accountantId, ActivityLogActions.TransferDenied, $"Afviste overførsel for {UsernameOf(request.UserId)} på {request.Hours:0.##} timer. Begrundelse: {validReason}");

        transaction.Commit();

        return new HolidayTransferDecisionDTO(
            request.Id,
            HolidayTransferRequestStatus.Denied,
            accountantId,
            now,
            validReason);
    }


    private static string ValidateReason(string? reason)
    {
        var trimmed = reason?.Trim() ?? "";

        if (trimmed.Length == 0)
            throw new BadRequestException("A reason is required when denying a holiday transfer request");

        if (trimmed.Length > MaxReasonLength)
            throw new BadRequestException("The denial reason must not exceed 500 characters");

        return trimmed;
    }


    private HolidayTransferRequest FindPending(Guid requestId)
    {
        var request = db.HolidayTransferRequests.FirstOrDefault(r =>
            r.Id == requestId)
            ?? throw new NotFoundException("The holiday transfer request was not found");

        if (request.Status != HolidayTransferRequestStatus.Pending)
            throw new BadRequestException("Only pending holiday transfer requests can be approved or denied");

        return request;
    }


    // Creates the next period's account if it does not already exist
    private HolidayAccount GetOrCreateTargetAccount(HolidayAccount sourceAccount)
    {
        var targetPeriodStart = sourceAccount.EarningEnd.AddDays(1);

        var rules = GetTargetRuleSet(targetPeriodStart);

        var template = HolidayService.NewAccountFor(
            sourceAccount.HolidayType,
            sourceAccount.UserId,
            targetPeriodStart,
            rules);

        var existing = db.HolidayAccounts.FirstOrDefault(a =>
            a.UserId == sourceAccount.UserId &&
            a.HolidayType == sourceAccount.HolidayType &&
            a.EarningStart == template.EarningStart);

        if (existing != null)
        {
            if (existing.Status != HolidayAccountStatus.Open)
                throw new BadRequestException("The next holiday period is already closed and cannot receive the transfer");

            return existing;
        }

        template.Id = Guid.NewGuid();
        template.Status = HolidayAccountStatus.Open;
        template.CreatedAt = clock.GetUtcNow().UtcDateTime;

        db.Insert(template);

        return template;
    }


    private HolidayRuleSet GetTargetRuleSet(DateOnly targetPeriodStart)
    {
        return db.HolidayRuleSets
            .Where(r =>
                r.IsActive &&
                r.ValidFrom <= targetPeriodStart)
            .OrderByDescending(r => r.ValidFrom)
            .FirstOrDefault()
            ?? throw new BadRequestException("No active holiday rule set was found for the next holiday period");
    }


    private string UsernameOf(string userId)
    {
        return db.Users
            .Where(u => u.UserId == userId)
            .Select(u => u.Username)
            .FirstOrDefault() ?? userId;
    }
}
