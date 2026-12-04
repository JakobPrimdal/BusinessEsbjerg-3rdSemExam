using System.Globalization;
using Infrastructure;
using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using LinqToDB;
using LinqToDB.Data;
using Service.DTOs;
using Service.Exceptions;
using Service.Interfaces;

namespace Service;

// Uses the same scoped HolidayDb as the activity log, so a change and its log row are saved together.
public class UserAdminService(HolidayDb db, IActivityLogService activityLog, TimeProvider clock) : IUserAdminService
{
    public const string UserNotFoundError = "Brugeren blev ikke fundet";
    public const string OwnAccountError = "Du kan ikke ændre rolle på eller deaktivere din egen konto";
    public const string UnknownRoleError = "Ukendt rolle";
    public const string RoleTakenError = "Der kan kun være én aktiv bruger med denne rolle";
    public const string AlreadyInactiveError = "Brugeren er allerede deaktiveret";
    public const string AlreadyActiveError = "Brugeren er allerede aktiv";

    public List<AdminUserDTO> GetUsers()
    {
        var today = Today();
        var users = db.Users.ToList();
        var hours = db.WorkHours.ToList();

        return users
            .OrderByDescending(u => u.IsActive)
            .ThenBy(u => u.Username)
            .Select(u => ToDTO(u,
                CurrentOf(
                    db.WorkHours
                        .Where(h => h.UserId == u.UserId && h.IsActive)
                        .ToList(),
                    h => h.ValidFrom,
                    h => h.CreatedAt,
                    today)))
            .ToList();
    }

    public AdminUserDetailDTO GetUser(string userId)
    {
        var user = FindUser(userId);
        var today = Today();

        var hours = db.WorkHours.Where(h => h.UserId == userId).ToList();

        return new AdminUserDetailDTO(
            ToDTO(user, CurrentOf(hours, h => h.ValidFrom, h => h.CreatedAt, today)),
            hours.OrderByDescending(h => h.ValidFrom).ThenByDescending(h => h.CreatedAt)
                .Select(wh => new WorkHourDTO(
                    wh.Id,
                    wh.ValidFrom,
                    Day(wh.MonStart, wh.MonEnd),
                    Day(wh.TueStart, wh.TueEnd),
                    Day(wh.WedStart, wh.WedEnd),
                    Day(wh.ThuStart, wh.ThuEnd),
                    Day(wh.FriStart, wh.FriEnd),
                    HolidayService.WeeklyHours(wh),
                    wh.IsActive))
                .ToList());
    }

    public AdminUserDTO ChangeRole(string userId, string role, string adminId)
    {
        if (userId == adminId)
            throw new BadRequestException(OwnAccountError);
        if (!Enum.TryParse<UserRole>(role, ignoreCase: true, out var newRole) || !Enum.IsDefined(newRole))
            throw new BadRequestException(UnknownRoleError);

        var user = FindUser(userId);
        if (user.Role == newRole)
            return Summary(user);

        if (user.IsActive)
            EnsureRoleIsFree(newRole, userId);

        var oldRole = user.Role;
        using var transaction = db.BeginTransaction();
        db.Users.Where(u => u.UserId == userId).Set(u => u.Role, newRole).Update();
        activityLog.Log(adminId, ActivityLogActions.UserRoleChanged,
            $"Ændrede rollen for {user.Username} fra {RoleName(oldRole)} til {RoleName(newRole)}");
        transaction.Commit();

        user.Role = newRole;
        return Summary(user);
    }

    // The account can no longer log in, and an employee stops earning holiday from today.
    // Nothing is deleted from the history: earned holiday, requests and logs stay.
    public AdminUserDTO Deactivate(string userId, string adminId)
    {
        if (userId == adminId)
            throw new BadRequestException(OwnAccountError);

        var user = FindUser(userId);
        if (!user.IsActive)
            throw new BadRequestException(AlreadyInactiveError);

        var today = Today();
        using var transaction = db.BeginTransaction();

        db.Users.Where(u => u.UserId == userId).Set(u => u.IsActive, false).Update();

        if (user.Role == UserRole.User && db.WorkHours.Any(h => h.UserId == userId))
        {
            // Planned schedules that have not started yet will not happen now
            db.WorkHours.Where(h => h.UserId == userId && h.ValidFrom > today).Delete();

            // 0 hours from today: the monthly job and the balance projection stop earning holiday here
            db.Insert(new WorkHour
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                ValidFrom = today,
                CreatedAt = clock.GetUtcNow().UtcDateTime
            });
        }

        activityLog.Log(adminId, ActivityLogActions.UserDeactivated, $"Deaktiverede brugeren {user.Username}");
        transaction.Commit();

        user.IsActive = false;
        return Summary(user);
    }

    // The account can log in again. Work hours are not restored the admin registers new ones.
    public AdminUserDTO Activate(string userId, string adminId)
    {
        var user = FindUser(userId);
        if (user.IsActive)
            throw new BadRequestException(AlreadyActiveError);

        EnsureRoleIsFree(user.Role, userId);

        using var transaction = db.BeginTransaction();
        db.Users.Where(u => u.UserId == userId).Set(u => u.IsActive, true).Update();
        activityLog.Log(adminId, ActivityLogActions.UserActivated, $"Genaktiverede brugeren {user.Username}");
        transaction.Commit();

        user.IsActive = true;
        return Summary(user);
    }

    // helpers
    public static string RoleName(UserRole role) => role switch
    {
        UserRole.User => "Medarbejder",
        UserRole.Accountant => "Ferieansvarlig",
        UserRole.Admin => "Administrator",
        _ => role.ToString()
    };

    public static T? CurrentOf<T>(IEnumerable<T> rows, Func<T, DateOnly> validFrom, Func<T, DateTime> createdAt,
        DateOnly date) where T : class
        => rows.Where(r => validFrom(r) <= date)
            .OrderByDescending(validFrom)
            .ThenByDescending(createdAt)
            .FirstOrDefault();

    // There may only be one active Admin and one active Accountant
    private void EnsureRoleIsFree(UserRole role, string userId)
    {
        if (role is not (UserRole.Admin or UserRole.Accountant))
            return;
        if (db.Users.Any(u => u.Role == role && u.IsActive && u.UserId != userId))
            throw new BadRequestException(RoleTakenError);
    }

    private User FindUser(string userId)
        => db.Users.FirstOrDefault(u => u.UserId == userId) ?? throw new NotFoundException(UserNotFoundError);

    private AdminUserDTO Summary(User user)
    {
        var today = Today();
        return ToDTO(user,
            CurrentOf(
                db.WorkHours
                    .Where(h => h.UserId == user.UserId && h.IsActive)
                    .ToList(),
                h => h.ValidFrom,
                h => h.CreatedAt,
                today));
    }

    private static AdminUserDTO ToDTO(User user, WorkHour? hours)
        => new(
            user.UserId,
            user.Username,
            new RoleDTO { Id = user.Role, Name = user.Role.ToString() },
            user.IsActive,
            hours is null ? null : HolidayService.WeeklyHours(hours));

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
    
    private static WorkDayDTO Day(string? start, string? end) => new(start, end);
}