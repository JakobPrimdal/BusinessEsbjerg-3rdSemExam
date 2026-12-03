namespace Service.DTOs;

// One row in the admin's user list. Hours and salary are the ones that apply today (null if none).
public record AdminUserDTO(
    string UserId,
    string Username,
    RoleDTO Role,
    bool IsActive,
    decimal? WeeklyHours,
    decimal? MonthlySalary);

// One user with the full history of work hours and salary, newest first
public record AdminUserDetailDTO(
    AdminUserDTO User,
    List<WorkHourDTO> WorkHours,
    List<SalaryDTO> Salaries);

public record WorkHourDTO(
    Guid Id,
    DateOnly ValidFrom,
    decimal MonHours,
    decimal TueHours,
    decimal WedHours,
    decimal ThuHours,
    decimal FriHours,
    decimal WeeklyHours);

public record SalaryDTO(
    Guid Id,
    DateOnly ValidFrom,
    decimal MonthlySalary);

public record ChangeRoleDTO(string Role);   // the enum name

public record SetSalaryDTO(DateOnly ValidFrom, decimal MonthlySalary);