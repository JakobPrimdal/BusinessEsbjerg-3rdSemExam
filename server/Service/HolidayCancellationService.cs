using Infrastructure;
using Infrastructure.Entities;
using LinqToDB;
using Service.DTOs;
using Service.Exceptions;
using Service.Interfaces;

namespace Service;
public class HolidayCancellationService(HolidayDb db, 
    IHolidayService holidayService, 
    TimeProvider clock, 
    IActivityLogService activityLog) : IHolidayCancellationService
{
    public const string RequestNotFoundError = "Ferieanmodningen blev ikke fundet";
    public const string AlreadyStartedError = "Ferien er allerede startet og kan ikke annulleres";
    public const string CannotCancelError = "Kun ventende eller godkendte ferieanmodninger kan annulleres";
    public const string NotCancellationRequestedError = "Der er ingen ventende annullering for denne ferie";
    public const string StatusChangedError = "Ferieanmodningen er blevet ændret. Prøv igen";
    
    public List<MyHolidayRequestDTO> GetMyRequests(string userId)
    {
        var today = Today();
        return db.HolidayRequests
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.StartDate)
            .ThenByDescending(r => r.CreatedAt)
            .ToList()
            .Select(r => new MyHolidayRequestDTO(
                r.Id, r.HolidayType, r.StartDate, r.EndDate, r.Hours, r.Status, r.CreatedAt,
                r.DecisionReason, r.CancellationDecisionReason,
                CanCancel: CanCancel(r, today),
                CancelNeedsApproval: r.Status == HolidayRequestStatus.Approved))
            .ToList();
    }

    public static bool CanCancel(HolidayRequest request, DateOnly today)
        => request.Status == HolidayRequestStatus.Pending
           || (request.Status == HolidayRequestStatus.Approved && request.StartDate > today);

    public HolidayCancellationDTO Cancel(string userId, Guid requestId)
    {
        var request = db.HolidayRequests.FirstOrDefault(r => r.Id == requestId && r.UserId == userId)
                      ?? throw new NotFoundException(RequestNotFoundError);

        if (request.Status == HolidayRequestStatus.Pending)
            return WithdrawPending(request);

        if (request.Status == HolidayRequestStatus.Approved)
        {
            if (request.StartDate <= Today())
                throw new BadRequestException(AlreadyStartedError);
            return RequestCancellation(request);
        }

        throw new BadRequestException(CannotCancelError);
    }

    private HolidayCancellationDTO WithdrawPending(HolidayRequest request)
    {
        using var transaction = db.BeginTransaction();

        var updated = db.HolidayRequests
            .Where(r => r.Id == request.Id && r.Status == HolidayRequestStatus.Pending)
            .Set(r => r.Status, HolidayRequestStatus.Withdrawn)
            .Update();
        if (updated == 0)
            throw new BadRequestException(StatusChangedError);

        activityLog.Log(request.UserId, ActivityLogActions.HolidayWithdrawn, $"Trak ferieanmodning tilbage: {request.StartDate:dd.MM.yyyy}-{request.EndDate:dd.MM.yyyy}");

        transaction.Commit();

        return new HolidayCancellationDTO(request.Id, HolidayRequestStatus.Withdrawn, HoursReturned: true, request.Hours);
    }
    
    private HolidayCancellationDTO RequestCancellation(HolidayRequest request)
    {
        using var transaction = db.BeginTransaction();

        var updated = db.HolidayRequests
            .Where(r => r.Id == request.Id && r.Status == HolidayRequestStatus.Approved)
            .Set(r => r.Status, HolidayRequestStatus.CancellationRequested)
            .Set(r => r.CancellationRequestedAt, clock.GetUtcNow().UtcDateTime)
            // a new request clears an earlier denied one
            .Set(r => r.CancellationDecidedBy, (string?)null)
            .Set(r => r.CancellationDecidedAt, (DateTime?)null)
            .Set(r => r.CancellationDecisionReason, (string?)null)
            .Update();
        if (updated == 0)
            throw new BadRequestException(StatusChangedError);
        
        activityLog.Log(request.UserId, ActivityLogActions.CancellationRequested,
            $"Anmodede om annullering af ferie: {request.StartDate:dd.MM.yyyy}-{request.EndDate:dd.MM.yyyy}");

        transaction.Commit();

        return new HolidayCancellationDTO(request.Id, HolidayRequestStatus.CancellationRequested,
            HoursReturned: false, request.Hours);
    }
    

    public List<CancellationRequestDTO> GetCancellationRequests()
        => (from r in db.HolidayRequests
            join u in db.Users on r.UserId equals u.UserId
            where r.Status == HolidayRequestStatus.CancellationRequested
            orderby r.CancellationRequestedAt, r.StartDate
            select new { Request = r, u.Username })
            .ToList()
            .Select(p => new CancellationRequestDTO(
                p.Request.Id, p.Request.UserId, p.Username, p.Request.HolidayType,
                p.Request.StartDate, p.Request.EndDate, p.Request.Hours,
                p.Request.CancellationRequestedAt ?? p.Request.CreatedAt))
            .ToList();

    public CancellationDecisionDTO ApproveCancellation(Guid requestId, string accountantId)
    {
        var request = FindCancellationRequested(requestId);
        // Holiday that has started is being taken, so its hours can not be given back
        if (request.StartDate <= Today())
            throw new BadRequestException(AlreadyStartedError);

        var now = clock.GetUtcNow().UtcDateTime;
        
        using var transaction = db.BeginTransaction();
        var updated = db.HolidayRequests
            .Where(r => r.Id == request.Id && r.Status == HolidayRequestStatus.CancellationRequested)
            .Set(r => r.Status, HolidayRequestStatus.Cancelled)
            .Set(r => r.CancellationDecidedBy, accountantId)
            .Set(r => r.CancellationDecidedAt, now)
            .Set(r => r.CancellationDecisionReason, (string?)null)
            .Update();
        if (updated == 0)
            throw new BadRequestException(NotCancellationRequestedError);

        var returned = holidayService.RecordReversal(request, accountantId);
       
        activityLog.Log(accountantId, ActivityLogActions.CancellationApproved,
            $"Godkendte annullering for {holidayService.UsernameOf(request.UserId)}: {request.StartDate:dd.MM.yyyy}-{request.EndDate:dd.MM.yyyy}, {returned:0.##} timer tilbage");
        transaction.Commit();
        
        return new CancellationDecisionDTO(request.Id, HolidayRequestStatus.Cancelled, accountantId, now,
            Reason: null, returned);
    }
    
    public CancellationDecisionDTO DenyCancellation(Guid requestId, string accountantId, string? reason)
    {
        var validReason = HolidayDecisionService.ValidateReason(reason);
        var request = FindCancellationRequested(requestId);
        var now = clock.GetUtcNow().UtcDateTime;

        var updated = db.HolidayRequests
            .Where(r => r.Id == request.Id && r.Status == HolidayRequestStatus.CancellationRequested)
            .Set(r => r.Status, HolidayRequestStatus.Approved)
            .Set(r => r.CancellationDecidedBy, accountantId)
            .Set(r => r.CancellationDecidedAt, now)
            .Set(r => r.CancellationDecisionReason, validReason)
            .Update();
        if (updated == 0)
            throw new BadRequestException(NotCancellationRequestedError);
       
        activityLog.Log(accountantId, ActivityLogActions.CancellationDenied,
            $"Afviste annullering for {holidayService.UsernameOf(request.UserId)}: {request.StartDate:dd.MM.yyyy}-{request.EndDate:dd.MM.yyyy}. Begrundelse: {validReason}");

        return new CancellationDecisionDTO(request.Id, HolidayRequestStatus.Approved, accountantId, now,
            validReason, HoursReturned: 0);
    }

    private HolidayRequest FindCancellationRequested(Guid requestId)
    {
        var request = db.HolidayRequests.FirstOrDefault(r => r.Id == requestId)
                      ?? throw new NotFoundException(RequestNotFoundError);
        if (request.Status != HolidayRequestStatus.CancellationRequested)
            throw new BadRequestException(NotCancellationRequestedError);
        return request;
    }

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
}