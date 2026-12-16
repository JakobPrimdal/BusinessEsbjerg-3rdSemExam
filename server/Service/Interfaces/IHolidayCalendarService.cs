using Service.DTOs;

namespace Service.Interfaces;

public interface IHolidayCalendarService
{
    public List<HolidayCalendarEntryDTO> GetCalendar(string userId, DateOnly from, DateOnly to,
        bool showAllPending = false); // ADDED showAllPending: the accountant sees everyone's pending holiday
}