using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Service.DTOs;
using Service.Interfaces;

namespace Api.Controllers;

// Admin-only user management. Deactivate keeps holiday history and logs.
// Work hours are set with the existing POST holiday/AddWorkHours.
[Authorize(Roles = "Admin")]
public class UserAdminController(IUserAdminService userAdminService) : ControllerBase
{
    [HttpGet("users/" + nameof(GetUsers))]
    public List<AdminUserDTO> GetUsers()
        => userAdminService.GetUsers();

    [HttpGet("users/" + nameof(GetUser) + "/{userId}")]
    public AdminUserDetailDTO GetUser(string userId)
        => userAdminService.GetUser(userId);

    [HttpPost("users/" + nameof(ChangeRole) + "/{userId}")]
    public AdminUserDTO ChangeRole(string userId, [FromBody] ChangeRoleDTO dto)
        => userAdminService.ChangeRole(userId, dto.Role, CurrentUserId());

    [HttpPost("users/" + nameof(SetSalary) + "/{userId}")]
    public SalaryDTO SetSalary(string userId, [FromBody] SetSalaryDTO dto)
        => userAdminService.SetSalary(userId, dto, CurrentUserId());

    [HttpPost("users/" + nameof(Deactivate) + "/{userId}")]
    public AdminUserDTO Deactivate(string userId)
        => userAdminService.Deactivate(userId, CurrentUserId());

    [HttpPost("users/" + nameof(Activate) + "/{userId}")]
    public AdminUserDTO Activate(string userId)
        => userAdminService.Activate(userId, CurrentUserId());

    private string CurrentUserId()
        => User.FindFirstValue(JwtRegisteredClaimNames.Sub)!;
}