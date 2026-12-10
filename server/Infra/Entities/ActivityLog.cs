using LinqToDB.Mapping;

namespace Infrastructure.Entities;

// One row per action someone performed. Rows are only ever inserted, never updated or deleted.
public class ActivityLog
{
    [PrimaryKey] public Guid Id { get; set; }
    public string? UserId { get; set; }
    public string Username { get; set; } = "";

    public string Action { get; set; } = "";
    public string Details { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}

public static class ActivityLogActions
{
    public const string UserCreated = "user.created";
    public const string WorkHoursAdded = "workhours.added";
    public const string WorkHoursToggled = "workhours.toggled";
    public const string MonthlyHolidayAdded = "holiday.monthly-added";
    public const string HolidayRequested = "holiday.requested";
    public const string HolidayApproved = "holiday.approved";
    public const string HolidayDenied = "holiday.denied";
    public const string RuleSetCreated = "ruleset.created";
    public const string RuleSetToggled = "ruleset.toggled";
    public const string HolidayWithdrawn = "holiday.withdrawn";
    public const string CancellationRequested = "holiday.cancellation-requested";
    public const string CancellationApproved = "holiday.cancellation-approved";
    public const string CancellationDenied = "holiday.cancellation-denied";
    public const string TransferRequested = "holiday.transfer-requested";
    public const string TransferApproved = "holiday.transfer-approved";
    public const string TransferDenied = "holiday.transfer-denied";
    public const string ClosedDayCreated = "closedday.created";
    public const string ClosedDayUpdated = "closedday.updated";
    public const string ClosedDayToggled = "closedday.toggled";
    public const string UserRoleChanged = "user.role-changed";
    public const string UserDeactivated = "user.deactivated";
    public const string UserActivated = "user.activated";
    public const string HolidayExpired = "holiday.expired";
    public const string EmployeeLeft = "user.left";
}