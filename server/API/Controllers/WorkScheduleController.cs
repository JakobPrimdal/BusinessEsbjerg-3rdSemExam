using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.AspNetCore.Mvc;
using Service;
using Service.DTOs;
using Service.Interfaces;

namespace Api.Controllers;

[Authorize]
public class WorkScheduleController(IHolidayService service) : ControllerBase
{
    [Authorize(Roles = "Admin, Accountant")]
    [HttpPost("workschedule/" + nameof(ChangeWorkHours))]
    public IActionResult ChangeWorkHours([FromBody] CreateWorkHourDTO dto)
    {
        var row = service.ChangeWorkHours(dto, CurrentUserId());
        return Ok(new { row.Id, row.UserId, row.ValidFrom });
    }
    
    [Authorize(Roles = "Admin, Accountant")]
    [HttpPost("workschedule/" + nameof(ToggleWorkSchedule))]
    public IActionResult ToggleWorkSchedule(Guid id)
    {
        var schedule = service.ToggleWorkSchedule(id, CurrentUserId());

        return Ok(new
        {
            schedule.Id, schedule.UserId, schedule.ValidFrom, schedule.IsActive
        });
    }
    
    // Helpers
    
    private string CurrentUserId()
        => HttpContext.User.FindFirstValue(JwtRegisteredClaimNames.Sub)!;
}