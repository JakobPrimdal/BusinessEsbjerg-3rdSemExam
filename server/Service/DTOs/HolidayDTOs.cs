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
    
// The accountant's overview of all employees' balances for one holiday year
public record BalanceOverviewDTO(
    int Year,                 // the chosen holiday year, by the year its earning starts (2025 = 2025/26)
    List<int> Years,          // the years that can be picked, newest first
    List<EmployeeBalanceDTO> Employees);

public record EmployeeBalanceDTO(
    string UserId,
    string Username,
    bool IsActive,
    HolidayLedgerDTO Weeks1To5,
    HolidayLedgerDTO Week6);

public record HolidayLedgerDTO(
    decimal EarnedHours,      // earned so far in the year
    decimal HoursLeft);       // what is left today: approved holiday, expiry and transfers are subtracted

public record ExpiringHolidayDTO(
    string Username,
    string HolidayType,
    DateOnly Deadline,
    decimal HoursLeft,
    int DaysLeft);