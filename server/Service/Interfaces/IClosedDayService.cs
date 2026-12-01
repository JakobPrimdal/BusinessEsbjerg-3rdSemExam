using Service.DTOs;

namespace Service.Interfaces;

public interface IClosedDayService
{
    public List<ClosedDayResponseDTO> GetAllClosedDays();

    public ClosedDayResponseDTO CreateClosedDay(ClosedDayRequestDTO dto, string userId);

    public ClosedDayResponseDTO UpdateClosedDay(Guid id, ClosedDayRequestDTO dto, string userId);

    public ClosedDayResponseDTO ToggleIsDeleted(Guid id, string userId);

    public HashSet<DateOnly> GetClosedDatesBetween(DateOnly start, DateOnly end);
}