using Service.DTOs;

namespace Service.Interfaces;

public interface IAuthService
{
    // createdBy for the activity log
    public Task<UserDTO> Register(RegisterRequestDTO dto, string? createdBy = null);
    public Task<LoginResponseDTO> Login(LoginRequestDTO dto);
    public Task<UserDTO> GetUser(string userId);
}