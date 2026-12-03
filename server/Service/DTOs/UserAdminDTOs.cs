namespace Service.DTOs;

// One row in the admin's user list. Hours are the ones that apply today (null if none).
public record AdminUserDTO(
    string UserId,
    string Username,
    RoleDTO Role,
    bool IsActive,
    decimal? WeeklyHours);

// One user with the full history of work hours, newest first
public record AdminUserDetailDTO(
    AdminUserDTO User,
    List<WorkHourDTO> WorkHours);

public record WorkHourDTO(
    Guid Id,
    DateOnly ValidFrom,
    decimal MonHours,
    decimal TueHours,
    decimal WedHours,
    decimal ThuHours,
    decimal FriHours,
    decimal WeeklyHours);

public record ChangeRoleDTO(string Role);   // the enum name