using Infrastructure.Entities;
using Service.DTOs;

namespace Service.Interfaces;

public interface IHolidayTransferService
{
    public HolidayTransferRequestDTO CreateTransferRequest(string userId, CreateHolidayTransferRequestDTO dto);
    
    public List<HolidayTransferRequestDTO> GetTransferRequestsByUser(string userId);
    
    public void ValidateForDecision(HolidayTransferRequest request, HolidayAccount account);
}