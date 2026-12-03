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
    public const string EmployeeOnlyError = "Løn kan kun registreres for medarbejdere";
    public const string SalaryRangeError = "Månedslønnen skal være mellem 1 og 1.000.000 kr.";
    public const string AlreadyInactiveError = "Brugeren er allerede deaktiveret";
    public const string AlreadyActiveError = "Brugeren er allerede aktiv";

    private const decimal MaxMonthlySalary = 1_000_000m;

    public List<AdminUserDTO> GetUsers()
    {
        var today = Today();
        var users = db.Users.ToList();
        var hours = db.WorkHours.ToList();
        var salaries = db.Salaries.ToList();

        return users
            .OrderByDescending(u => u.IsActive)
            .ThenBy(u => u.Username)
            .Select(u => ToDTO(u,
                CurrentOf(hours.Where(h => h.UserId == u.UserId), h => h.ValidFrom, h => h.CreatedAt, today),
                CurrentOf(salaries.Where(s => s.UserId == u.UserId), s => s.ValidFrom, s => s.CreatedAt, today)))
            .ToList();
    }

    public AdminUserDetailDTO GetUser(string userId)
    {
        var user = FindUser(userId);
        var today = Today();

        var hours = db.WorkHours.Where(h => h.UserId == userId).ToList();
        var salaries = db.Salaries.Where(s => s.UserId == userId).ToList();

        return new AdminUserDetailDTO(
            ToDTO(user,
                CurrentOf(hours, h => h.ValidFrom, h => h.CreatedAt, today),
                CurrentOf(salaries, s => s.ValidFrom, s => s.CreatedAt, today)),
            hours.OrderByDescending(h => h.ValidFrom).ThenByDescending(h => h.CreatedAt)
                .Select(h => new WorkHourDTO(h.Id, h.ValidFrom, h.MonHours, h.TueHours, h.WedHours, h.ThuHours,
                    h.FriHours, HolidayService.WeeklyHours(h)))
                .ToList(),
            salaries.OrderByDescending(s => s.ValidFrom).ThenByDescending(s => s.CreatedAt)
                .Select(s => new SalaryDTO(s.Id, s.ValidFrom, s.MonthlySalary))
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

    public SalaryDTO SetSalary(string userId, SetSalaryDTO dto, string adminId)
    {
        var user = FindUser(userId);
        if (user.Role != UserRole.User)
            throw new BadRequestException(EmployeeOnlyError);
        if (dto.MonthlySalary < 1 || dto.MonthlySalary > MaxMonthlySalary)
            throw new BadRequestException(SalaryRangeError);

        var row = new Salary
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ValidFrom = dto.ValidFrom,
            MonthlySalary = Math.Round(dto.MonthlySalary, 2, MidpointRounding.AwayFromZero),
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };

        using var transaction = db.BeginTransaction();
        db.Insert(row);
        activityLog.Log(adminId, ActivityLogActions.SalaryChanged,
            $"Registrerede løn for {user.Username} fra {dto.ValidFrom:dd.MM.yyyy}: {row.MonthlySalary:0.00} kr./md.");
        transaction.Commit();

        return new SalaryDTO(row.Id, row.ValidFrom, row.MonthlySalary);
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

    // The account can log in again. Work hours are not restored: the admin registers new ones.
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

    // Danish role names for the log
    public static string RoleName(UserRole role) => role switch
    {
        UserRole.User => "Medarbejder",
        UserRole.Accountant => "Ferieansvarlig",
        UserRole.Admin => "Administrator",
        _ => role.ToString()
    };

    // The row that applies on a date: the newest ValidFrom on or before it (latest created wins on the same day)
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
            CurrentOf(db.WorkHours.Where(h => h.UserId == user.UserId).ToList(), h => h.ValidFrom, h => h.CreatedAt, today),
            CurrentOf(db.Salaries.Where(s => s.UserId == user.UserId).ToList(), s => s.ValidFrom, s => s.CreatedAt, today));
    }

    private static AdminUserDTO ToDTO(User user, WorkHour? hours, Salary? salary)
        => new(
            user.UserId,
            user.Username,
            new RoleDTO { Id = user.Role, Name = user.Role.ToString() },
            user.IsActive,
            hours is null ? null : HolidayService.WeeklyHours(hours),
            salary?.MonthlySalary);

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
}