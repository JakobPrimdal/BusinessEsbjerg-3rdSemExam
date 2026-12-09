namespace Service.DTOs;

public record RegisterLeaveDTO(DateOnly LastWorkingDay);

public record EmployeeLeaveDTO(
    string Username,
    DateOnly LastWorkingDay,
    decimal Weeks1To5Hours,
    decimal Week6Hours,
    int CancelledRequests);