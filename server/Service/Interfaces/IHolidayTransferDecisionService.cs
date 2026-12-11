using Service.DTOs;

namespace Service.Interfaces;

public interface IHolidayTransferDecisionService
{
    public List<PendingHolidayTransferRequestDTO> GetPendingRequests();
    
    public HolidayTransferDecisionDTO Approve(Guid requestId, string accountantId);
    
    public HolidayTransferDecisionDTO DenyPendingRequest(Guid requestId, string accountantId, string? reason);
}