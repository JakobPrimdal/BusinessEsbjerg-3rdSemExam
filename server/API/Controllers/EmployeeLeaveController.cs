using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Service;
using Service.DTOs;

namespace Api.Controllers;

public class EmployeeLeaveController(EmployeeLeaveService leaveService) : ControllerBase
{
    [Authorize(Roles = "Admin")]
    [HttpPost("users/" + nameof(RegisterLeave) + "/{userId}")]
    public EmployeeLeaveDTO RegisterLeave(string userId, [FromBody] RegisterLeaveDTO dto)
        => leaveService.RegisterLeave(userId, dto.LastWorkingDay, CurrentUserId());

    private string CurrentUserId()
        => User.FindFirstValue(JwtRegisteredClaimNames.Sub)!;
}