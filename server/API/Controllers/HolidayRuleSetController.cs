using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.DTOs;
using Service.Interfaces;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Api.Controllers;

[Authorize]
public class HolidayRuleSetController(IHolidayRuleSetService ruleSetService) : ControllerBase
{
    [HttpGet("ruleset/" + nameof(GetHolidayRuleSets))]
    public ActionResult<IReadOnlyList<HolidayRuleSetDTOs.HolidayRuleSetResponseDTO>> GetHolidayRuleSets()
    {
        return Ok(ruleSetService.GetAllRuleSets());
    }

    [HttpGet("ruleset/" + nameof(GetCurrent))]
    public ActionResult<HolidayRuleSetDTOs.HolidayRuleSetResponseDTO> GetCurrent()
    {
        return ruleSetService.GetCurrentRuleSet()!;
    }

    [HttpGet("ruleset/" + nameof(GetHolidayRuleSetByDate))]
    public ActionResult<HolidayRuleSetDTOs.HolidayRuleSetResponseDTO> GetHolidayRuleSetByDate(DateOnly date)
    {
        return ruleSetService.GetRulesForDate(date)!;
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("ruleset/" + nameof(CreateHolidayRuleSet))]
    public ActionResult<HolidayRuleSetDTOs.HolidayRuleSetResponseDTO> CreateHolidayRuleSet([FromBody] HolidayRuleSetDTOs.HolidayRuleSetRequestDTO dto)
    {
        var username = User.Identity!.Name!;
        var userId = User.FindFirstValue(JwtRegisteredClaimNames.Sub)!;

        return ruleSetService.CreateVersion(dto, username, userId);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("ruleset/" + nameof(ToggleActive))]
    public ActionResult<HolidayRuleSetDTOs.HolidayRuleSetResponseDTO> ToggleActive(Guid id)
    {
        return ruleSetService.ToggleActive(id, User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
    }

    [HttpGet("ruleset/" + nameof(GetRulesById))]
    public ActionResult<HolidayRuleSetDTOs.HolidayRuleSetResponseDTO> GetRulesById(Guid id)
    {
        return ruleSetService.GetRulesById(id);
    }
}