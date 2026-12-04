using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Service.DTOs;
using Service.Interfaces;

namespace Api.Controllers;

// Accountant only has read access whereas Admin has full CRUD access
public class UserAdminController(IUserAdminService userAdminService) : ControllerBase
{
    [Authorize(Roles = "Admin, Accountant")]
    [HttpGet("users/" + nameof(GetUsers))]
    public List<AdminUserDTO> GetUsers()
        => userAdminService.GetUsers();

    [Authorize(Roles = "Admin, Accountant")]
    [HttpGet("users/" + nameof(GetUser) + "/{userId}")]
    public AdminUserDetailDTO GetUser(string userId)
        => userAdminService.GetUser(userId);

    [Authorize(Roles = "Admin")]
    [HttpPost("users/" + nameof(ChangeRole) + "/{userId}")]
    public AdminUserDTO ChangeRole(string userId, [FromBody] ChangeRoleDTO dto)
        => userAdminService.ChangeRole(userId, dto.Role, CurrentUserId());

    [Authorize(Roles = "Admin")]
    [HttpPost("users/" + nameof(Deactivate) + "/{userId}")]
    public AdminUserDTO Deactivate(string userId)
        => userAdminService.Deactivate(userId, CurrentUserId());

    [Authorize(Roles = "Admin")]
    [HttpPost("users/" + nameof(Activate) + "/{userId}")]
    public AdminUserDTO Activate(string userId)
        => userAdminService.Activate(userId, CurrentUserId());

    private string CurrentUserId()
        => User.FindFirstValue(JwtRegisteredClaimNames.Sub)!;
}