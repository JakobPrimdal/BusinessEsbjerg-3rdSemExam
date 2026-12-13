using Infrastructure;
using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using LinqToDB;
using LinqToDB.Data;
using Service.DTOs;
using Service.Exceptions;
using Service.Interfaces;

namespace Service;

public class EmployeeLeaveService(HolidayDb db, 
    IHolidayService holidayService,
    IActivityLogService activityLog,
    TimeProvider clock) : IEmployeeLeaveService
{
    public const string UserNotFoundError = "Brugeren blev ikke fundet";
    public const string NotActiveEmployeeError = "Kun aktive medarbejdere kan fratræde";
    public const string LastDayInPastError = "Sidste arbejdsdag kan ikke ligge i fortiden";
    public const string LeftReason = "Medarbejderen er fratrådt";

    public EmployeeLeaveDTO RegisterLeave(string userId, DateOnly lastWorkingDay, string adminId)
    {
        var user = db.Users.FirstOrDefault(u => u.UserId == userId)
                   ?? throw new NotFoundException(UserNotFoundError);
        if (user.Role != UserRole.User || !user.IsActive)
            throw new BadRequestException(NotActiveEmployeeError);

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (lastWorkingDay < today)
            throw new BadRequestException(LastDayInPastError);

        var now = clock.GetUtcNow().UtcDateTime;
        using var transaction = db.BeginTransaction();

        // stop earning after the last working day
        db.WorkHours.Where(w => w.UserId == userId && w.ValidFrom > lastWorkingDay).Delete();
        db.Insert(new WorkHour { Id = Guid.NewGuid(), UserId = userId, ValidFrom = lastWorkingDay.AddDays(1), CreatedAt = now });

        // save all holiday earned up to the last working day
        var firstDay = db.WorkHours.Where(w => w.UserId == userId).Select(w => w.ValidFrom).ToList().Min();
        for (var month = new DateOnly(firstDay.Year, firstDay.Month, 1); month <= lastWorkingDay; month = month.AddMonths(1))
            holidayService.AddMonthlyHoliday(userId, month);

        // cancel every pending request and approved holiday ( hours of holiday that approved but would happen after last day of working go back to the balance)
        var requests = db.HolidayRequests
            .Where(r => r.UserId == userId &&
                        (r.Status == HolidayRequestStatus.Pending ||
                         ((r.Status == HolidayRequestStatus.Approved || r.Status == HolidayRequestStatus.CancellationRequested)
                          && r.StartDate > lastWorkingDay)))
            .ToList();
        foreach (var request in requests)
        {
            if (request.Status != HolidayRequestStatus.Pending)
                holidayService.RecordReversal(request, adminId);

            db.HolidayRequests.Where(r => r.Id == request.Id).Set(r => r.Status, HolidayRequestStatus.Cancelled).Update();
        }

        // deny transfer requests that are still waiting
        db.HolidayTransferRequests
            .Where(t => t.UserId == userId && t.Status == HolidayTransferRequestStatus.Pending)
            .Set(t => t.Status, HolidayTransferRequestStatus.Denied)
            .Set(t => t.DecisionReason, LeftReason)
            .Set(t => t.DecidedBy, adminId)
            .Set(t => t.DecidedAt, now)
            .Update();

        // what is left in the open accounts (earned used)
        var openLines = (from t in db.HolidayTransactions
                         join a in db.HolidayAccounts on t.HolidayAccountId equals a.Id
                         where t.UserId == userId && a.Status == HolidayAccountStatus.Open
                         select new { a.HolidayType, t.Hours })
                        .ToList();
        var weeks1To5 = openLines.Where(x => x.HolidayType == HolidayService.Weeks1To5).Sum(x => x.Hours);
        var week6 = openLines.Where(x => x.HolidayType == HolidayService.Week6).Sum(x => x.Hours);

        // close the accounts and deactivate the login
        db.HolidayAccounts
            .Where(a => a.UserId == userId && a.Status == HolidayAccountStatus.Open)
            .Set(a => a.Status, HolidayAccountStatus.Closed)
            .Update();
        db.Users.Where(u => u.UserId == userId).Set(u => u.IsActive, false).Update();

        activityLog.Log(adminId, ActivityLogActions.EmployeeLeft,
            $"Registrerede opsigelse for {user.Username}, sidste arbejdsdag {lastWorkingDay:dd.MM.yyyy}. " +
            $"Ubrugt ferie: {weeks1To5:0.##} timer (ferie), {week6:0.##} timer (6. ferieuge)");

        transaction.Commit();

        return new EmployeeLeaveDTO(user.Username, lastWorkingDay, weeks1To5, week6, requests.Count);
    }
}