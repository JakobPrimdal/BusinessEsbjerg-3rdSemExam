using Service.DTOs;

namespace Service.Interfaces;

public interface IHolidayCancellationService
{
    public List<MyHolidayRequestDTO> GetMyRequests(string userId);

    public HolidayCancellationDTO Cancel(string userId, Guid requestId);

    public List<CancellationRequestDTO> GetCancellationRequests();

    public CancellationDecisionDTO ApproveCancellation(Guid requestId, string accountantId);

    public CancellationDecisionDTO DenyCancellation(Guid requestId, string accountantId, string? reason);
}