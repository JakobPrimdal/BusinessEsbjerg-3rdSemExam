using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.AspNetCore.Mvc;
using Service.DTOs;
using Service.Interfaces;

namespace Api.Controllers;

[Authorize]
public class ClosedDayController(IClosedDayService service) : ControllerBase
{
    [HttpGet("closedday/" + nameof(GetClosedDays))]
    public ActionResult<List<ClosedDayResponseDTO>> GetClosedDays()
    {
        return Ok(service.GetAllClosedDays());
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("closedday/" + nameof(CreateClosedDay))]
    public ActionResult<ClosedDayResponseDTO> CreateClosedDay([FromBody] ClosedDayRequestDTO dto)
    {
        return service.CreateClosedDay(dto, CurrentUserId());
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("closedday/" + nameof(UpdateClosedDay))]
    public ActionResult<ClosedDayResponseDTO> UpdateClosedDay(Guid id, [FromBody] ClosedDayRequestDTO dto)
    {
        return service.UpdateClosedDay(id, dto, CurrentUserId());
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("closedday/" + nameof(ToggleDelete))]
    public ActionResult<ClosedDayResponseDTO> ToggleDelete(Guid id)
    {
        return service.ToggleIsDeleted(id, CurrentUserId());
    }
    
    // Helpers
    
    private string CurrentUserId()
        => HttpContext.User.FindFirstValue(JwtRegisteredClaimNames.Sub)!;
}