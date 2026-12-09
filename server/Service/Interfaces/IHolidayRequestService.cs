using Infrastructure.Entities;
using Service.DTOs;

namespace Service.Interfaces;

public interface IHolidayRequestService
{
    public HolidayRequestPreviewDTO Preview(string userId, CreateHolidayRequestDTO dto);

    public HolidayRequestDTO Create(string userId, CreateHolidayRequestDTO dto);

    public HolidayRequestService.RuleCheck CheckHolidayRules(string userId, string holidayType, DateOnly start, decimal hours, IReadOnlyList<WorkHour> schedules, Guid? existingRequestId = null);

    public List<HolidayRuleWarningDTO> CheckWarnings(string userId, string holidayType, DateOnly start, DateOnly end, int workingDays, IReadOnlyList<WorkHour> schedules, DateOnly madeOn, Guid? existingRequestId = null);

    public List<WorkHour> SchedulesFor(string userId);
}