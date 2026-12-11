namespace Service.DTOs;

public record HolidayBalanceDTO(
    string UserId,
    decimal Weeks1To5Hours,
    decimal Week6Hours,
    List<HolidayAccountDTO> Accounts);

public record HolidayAccountDTO(
    Guid Id,
    string HolidayType,
    DateOnly EarningStart,
    DateOnly EarningEnd,
    DateOnly UsageStart,
    DateOnly UsageEnd,
    DateOnly TransferDeadline,
    string Status,
    decimal BalanceHours,
    List<MonthlyHolidayDTO> Months,
    int DaysUntilExpiry,  // last day to use the hours (UsageEnd) minus today, negative when it has passed
    bool ExpiresSoon);    // see HolidayService.ExpiresSoon

public record MonthlyHolidayDTO(
    DateOnly Month,
    decimal Hours,
    decimal? WeeklyHours);
    
public record ExpiredHolidayDTO(
    string Username,
    string HolidayType,
    DateOnly UsageStart,
    DateOnly UsageEnd,
    decimal Hours);
    
public record ExpiringHolidayDTO(
    string Username,
    string HolidayType,
    DateOnly Deadline,
    decimal HoursLeft,
    int DaysLeft);