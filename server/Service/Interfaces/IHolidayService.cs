using Infrastructure.Entities;
using Service.DTOs;

namespace Service.Interfaces;

public interface IHolidayService
{
    public int AddMonthlyHolidayForAll(DateOnly anyDayInMonth, string? triggeredBy = null);

    public bool AddMonthlyHoliday(string userId, DateOnly anyDayInMonth);

    public decimal ProjectedBalance(string userId, string holidayType, DateOnly date, HolidayService.PlannedUse? notSavedYet = null, Guid? leaveOut = null);

    public void RecordUsage(HolidayRequest request, string decidedBy);

    public decimal RecordReversal(HolidayRequest request, string decidedBy);

    public decimal EarnedHoursForMonth(string userId, string holidayType, DateOnly anyDayInMonth);

    public int ExpireUnusedHoliday(DateOnly today);

    public List<ExpiredHolidayDTO> GetExpiredHoliday();

    public List<ExpiringHolidayDTO> GetExpiringHoliday();

    public BalanceOverviewDTO GetBalanceOverview(int? year = null);

    public HolidayBalanceDTO GetBalance(string userId);

    public WorkHour ChangeWorkHours(CreateWorkHourDTO dto, string? createdBy = null);

    public WorkHour ToggleWorkSchedule(Guid id, string adminId);

    public string UsernameOf(string userId);

    public HolidayRuleSet? RuleSetOn(DateOnly date);

    public decimal? RuleValueOn(string key, DateOnly date);
}