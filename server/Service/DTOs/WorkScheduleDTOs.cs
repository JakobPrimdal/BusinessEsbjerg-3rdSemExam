namespace Service.DTOs;

public record WorkDayDTO(string? Start, string? End);

public record CreateWorkHourDTO(
    string UserId,
    DateOnly ValidFrom,
    WorkDayDTO Mon,
    WorkDayDTO Tue,
    WorkDayDTO Wed,
    WorkDayDTO Thu,
    WorkDayDTO Fri);

public record WorkHourDTO(
    Guid Id,
    DateOnly ValidFrom,
    WorkDayDTO Mon,
    WorkDayDTO Tue,
    WorkDayDTO Wed,
    WorkDayDTO Thu,
    WorkDayDTO Fri,
    decimal WeeklyHours,
    bool IsActive);
    