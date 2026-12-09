using Service.DTOs;

namespace Service.Interfaces;

public interface IHolidayDecisionService
{
    public List<PendingHolidayRequestDTO> GetPending();

    public HolidayDecisionDTO Approve(Guid requestId, string accountantId);

    public HolidayDecisionDTO Deny(Guid requestId, string accountantId, string? reason);
}