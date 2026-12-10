using Service.DTOs;

namespace Service.Interfaces;

public interface IHolidayRuleSetService
{
    IReadOnlyList<HolidayRuleSetDTOs.HolidayRuleSetResponseDTO> GetAllRuleSets();
    
    HolidayRuleSetDTOs.HolidayRuleSetResponseDTO? GetRulesForDate(DateOnly date);

    HolidayRuleSetDTOs.HolidayRuleSetResponseDTO? GetCurrentRuleSet();

    HolidayRuleSetDTOs.HolidayRuleSetResponseDTO CreateVersion(HolidayRuleSetDTOs.HolidayRuleSetRequestDTO ruleSet, string createdBy, string? userId = null);

    HolidayRuleSetDTOs.HolidayRuleSetResponseDTO ToggleActive(Guid id, string userId);

    HolidayRuleSetDTOs.HolidayRuleSetResponseDTO GetRulesById(Guid id);
}