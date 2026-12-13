using Infrastructure;
using Infrastructure.Entities;
using LinqToDB;
using Service.DTOs;
using Service.Exceptions;
using Service.Interfaces;

namespace Service;

public class HolidayDecisionService(
    HolidayDb db,
     IHolidayService holidayService,
    IHolidayRequestService requestService,
    IClosedDayService closedDayService,
    TimeProvider clock,
    IActivityLogService activityLog) : IHolidayDecisionService
{
    public const string RequestNotFoundError = "Ferieanmodningen blev ikke fundet";
    public const string NotPendingError = "Kun ventende ferieanmodninger kan godkendes eller afvises";
    public const string ReasonRequiredError = "Der skal angives en begrundelse for afvisningen";
    public const string ReasonTooLongError = "Begrundelsen må højst være 500 tegn";
    public const string InactiveEmployeeError = "Medarbejderen er deaktiveret, så ferien kan ikke godkendes. Afvis anmodningen.";

    public const int MaxReasonLength = 500;

    // A denial needs a reason the employee can read. Returns the reason without extra spaces.
    public static string ValidateReason(string? reason)
    {
        var trimmed = reason?.Trim() ?? "";
        if (trimmed.Length == 0)
            throw new BadRequestException(ReasonRequiredError);
        if (trimmed.Length > MaxReasonLength)
            throw new BadRequestException(ReasonTooLongError);
        return trimmed;
    }

    public List<PendingHolidayRequestDTO> GetPending()
    {
        var pending = (from r in db.HolidayRequests
                       join u in db.Users on r.UserId equals u.UserId
                       where r.Status == HolidayRequestStatus.Pending
                       orderby r.CreatedAt, r.StartDate
                       select new { Request = r, u.Username, u.IsActive })
            .ToList();

        return pending
            .Select(p =>
            {
                var r = p.Request;
                var schedules = requestService.SchedulesFor(r.UserId);
                var rules = requestService.CheckHolidayRules(
                    r.UserId, r.HolidayType, r.StartDate, r.Hours, schedules, r.Id);

                // Same warnings the employee saw, with the notice counted from the day the request was made
                var closedDates = closedDayService.GetClosedDatesBetween(r.StartDate, r.EndDate);
                var workingDays = HolidayRequestService.CalculateCost(r.StartDate, r.EndDate, schedules, closedDates).WorkingDays;
                
                var warnings = requestService.CheckWarnings(
                    r.UserId, r.HolidayType, r.StartDate, r.EndDate, workingDays, schedules,
                    madeOn: DateOnly.FromDateTime(r.CreatedAt), existingRequestId: r.Id);

                // A deactivated employee is no longer employed: the request can only be denied
                var problem = p.IsActive ? rules.Error : InactiveEmployeeError;

                return new PendingHolidayRequestDTO(
                    r.Id, r.UserId, p.Username, r.HolidayType, r.StartDate, r.EndDate, r.Hours, r.CreatedAt,
                    rules.BalanceBefore, rules.BalanceAfter, problem, warnings);
            })
            .ToList();
    }
    
    public HolidayDecisionDTO Approve(Guid requestId, string accountantId)
    {
        var request = FindPending(requestId);
        if (!db.Users.Any(u => u.UserId == request.UserId && u.IsActive))
            throw new BadRequestException(InactiveEmployeeError);
        
        if (holidayService.RuleSetOn(request.StartDate) is null)       
            throw new BadRequestException(HolidayService.NoRuleSetError);
        
        var rules = requestService.CheckHolidayRules(request.UserId, request.HolidayType, request.StartDate,
            request.Hours, requestService.SchedulesFor(request.UserId), request.Id);
        if (rules.Error != null)
            throw new BadRequestException(rules.Error);
        
        using var transaction = db.BeginTransaction();
        var result = Decide(request, HolidayRequestStatus.Approved, accountantId, reason: null);
        holidayService.RecordUsage(request, accountantId);
        transaction.Commit();

        activityLog.Log(accountantId, ActivityLogActions.HolidayApproved,
            $"Godkendte ferie for {holidayService.UsernameOf(request.UserId)}: {request.StartDate:dd.MM.yyyy}-{request.EndDate:dd.MM.yyyy}");
        
        return result;
    }

    // Denies a pending request with a reason. Nothing is written to the ledger: the hours are no longer
    // planned, so they are back in the balance, and the dates can be requested again.
     public HolidayDecisionDTO Deny(Guid requestId, string accountantId, string? reason)
    {
        var validReason = ValidateReason(reason);
        var request = FindPending(requestId);
        var result = Decide(request, HolidayRequestStatus.Denied, accountantId, validReason);
        
        activityLog.Log(accountantId, ActivityLogActions.HolidayDenied,
            $"Afviste ferie for {holidayService.UsernameOf(request.UserId)}: {request.StartDate:dd.MM.yyyy}-{request.EndDate:dd.MM.yyyy}. Begrundelse: {validReason}");

        return result;
    }

    private HolidayRequest FindPending(Guid requestId)
    {
        var request = db.HolidayRequests.FirstOrDefault(r => r.Id == requestId)
                      ?? throw new NotFoundException(RequestNotFoundError);
        if (request.Status != HolidayRequestStatus.Pending)
            throw new BadRequestException(NotPendingError);
        return request;
    }

    // Saves the decision: who decided, when, and why (for a denial)
    private HolidayDecisionDTO Decide(HolidayRequest request, string status, string accountantId, string? reason)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        
        var updated = db.HolidayRequests
            .Where(r => r.Id == request.Id && r.Status == HolidayRequestStatus.Pending)
            .Set(r => r.Status, status)
            .Set(r => r.DecidedBy, accountantId)
            .Set(r => r.DecidedAt, now)
            .Set(r => r.DecisionReason, reason)
            .Update();
        if (updated == 0)
            throw new BadRequestException(NotPendingError);

        return new HolidayDecisionDTO(request.Id, status, accountantId, now, reason);
    }
}