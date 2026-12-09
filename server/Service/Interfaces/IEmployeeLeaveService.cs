using Service.DTOs;

namespace Service.Interfaces;

public interface IEmployeeLeaveService
{
    public EmployeeLeaveDTO RegisterLeave(string userId, DateOnly lastWorkingDay, string adminId);
}