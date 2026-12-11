using System.Security.Claims;
using Infrastructure.Entities.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Service.DTOs;
using Service.Interfaces;

namespace Api.Controllers;

public class HolidayTransferController(IHolidayTransferService transferService, IHolidayTransferDecisionService decisionService) : ControllerBase
{
    private const string Employee = nameof(UserRole.User);

    [Authorize(Roles = Employee)]
    [HttpPost("transfer/" + nameof(CreateTransferRequest))]
    public HolidayTransferRequestDTO CreateTransferRequest([FromBody] CreateHolidayTransferRequestDTO dto)
    {
        return transferService.CreateTransferRequest(CurrentUserId(), dto);
    }

    [Authorize(Roles = Employee)]
    [HttpGet("transfer/" + nameof(GetMyTransferRequests))]
    public List<HolidayTransferRequestDTO> GetMyTransferRequests()
    {
        return transferService.GetTransferRequestsByUser(CurrentUserId());
    }

    [Authorize(Roles = "Accountant")]
    [HttpGet("transfer/" + nameof(GetPendingTransferRequests))]
    public List<PendingHolidayTransferRequestDTO> GetPendingTransferRequests()
    {
        return decisionService.GetPendingRequests();
    }

    [Authorize(Roles = "Accountant")]
    [HttpPost("transfer/" + nameof(ApproveTransferRequest))]
    public HolidayTransferDecisionDTO ApproveTransferRequest(Guid requestId)
    {
        return decisionService.Approve(requestId, CurrentUserId());
    }

    [Authorize(Roles = "Accountant")]
    [HttpPost("transfer/" + nameof(DenyTransferRequest))]
    public HolidayTransferDecisionDTO DenyTransferRequest(Guid requestId, [FromBody] DenyHolidayTransferRequestDTO dto)
    {
        return decisionService.DenyPendingRequest(requestId, CurrentUserId(), dto.Reason);
    }


    // Helpers
    
    private string CurrentUserId()
        => HttpContext.User.FindFirstValue(JwtRegisteredClaimNames.Sub)!;
}
