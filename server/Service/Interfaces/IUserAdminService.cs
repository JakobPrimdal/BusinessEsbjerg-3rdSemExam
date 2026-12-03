using Service.DTOs;

namespace Service.Interfaces;

// The admin's tools for keeping the user list correct. Users are never deleted, only deactivated,
// so their holiday history and the activity log stay complete.
public interface IUserAdminService
{
    List<AdminUserDTO> GetUsers();
    AdminUserDetailDTO GetUser(string userId);

    // adminId is the admin doing it: used for the activity log and to stop admins locking themselves out
    AdminUserDTO ChangeRole(string userId, string role, string adminId);
    SalaryDTO SetSalary(string userId, SetSalaryDTO dto, string adminId);
    AdminUserDTO Deactivate(string userId, string adminId);
    AdminUserDTO Activate(string userId, string adminId);
}