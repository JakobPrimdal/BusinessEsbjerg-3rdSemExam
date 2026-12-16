using Infrastructure;
using Infrastructure.Entities;
using Service.DTOs;
using Service.Exceptions;
using Service.Interfaces;

namespace Service;

public class HolidayCalendarService(HolidayDb db) : IHolidayCalendarService
{
    public const string InvalidRangeError = "Slutdatoen skal ligge på eller efter startdatoen";
    public const string RangeTooLongError = "Kalenderen kan højst vise 366 dage ad gangen";
    private const int MaxDays = 366;

    public List<HolidayCalendarEntryDTO> GetCalendar(string userId, DateOnly from, DateOnly to,
        bool showAllPending = false) 
    {
        if (to < from)
            throw new BadRequestException(InvalidRangeError);
        if (to.DayNumber - from.DayNumber > MaxDays)
            throw new BadRequestException(RangeTooLongError);

        var rows = (from r in db.HolidayRequests
                    join u in db.Users on r.UserId equals u.UserId
                    where u.IsActive
                          // overlaps the period (also holiday that starts before or ends after it)
                          && r.StartDate <= to && r.EndDate >= @from
                          && (r.Status == HolidayRequestStatus.Approved
                              // still approved until the accountant accepts the cancellation
                              || r.Status == HolidayRequestStatus.CancellationRequested
                              // colleagues never see pending requests, only your own
                              || (r.Status == HolidayRequestStatus.Pending && (showAllPending || r.UserId == userId)))
                    orderby r.StartDate, u.Username
                    select new { u.Username, r.UserId, r.StartDate, r.EndDate, r.Status })
            .ToList();

        return rows.Select(r => new HolidayCalendarEntryDTO(
                r.Username,
                r.StartDate,
                r.EndDate,
                
                r.Status == HolidayRequestStatus.Pending ? HolidayRequestStatus.Pending : HolidayRequestStatus.Approved,
                IsMine: r.UserId == userId))
            .ToList();
    }
}