using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Service.Interfaces;
using Service.DTOs;

namespace Api.Controllers;

public class AuthController(IAuthService authService, IWebHostEnvironment environment, IConfiguration configuration) : ControllerBase
{
    [Authorize(Roles = "Admin")]
    [HttpPost("auth/" + nameof(Register))]
    public async Task<UserDTO> Register([FromBody] RegisterRequestDTO dto)
    {
        return await authService.Register(dto, CurrentUserId());
    }

    [HttpPost("auth/" + nameof(Login))]
    public async Task<UserDTO> Login([FromBody] LoginRequestDTO dto)
    {
        var result =  await authService.Login(dto);
        
        // The token goes into an HttpOnly cookie, not into the JSON body
        Response.Cookies.Append("jwt", result.Token, CookieSettings(DateTimeOffset.UtcNow.AddHours(2)));

        return result.User;
    }
    
    [HttpPost("auth/" + nameof(Logout))]
    public IActionResult Logout()
    {
        // JavaScript can't remove an HttpOnly cookie, so the server has to
        Response.Cookies.Delete("jwt", CookieSettings(null));
        return NoContent();
    }
    
    [Authorize]
    [HttpGet("auth/" + nameof(GetMe))]
    public async Task<UserDTO> GetMe()
    {
        return await authService.GetUser(CurrentUserId());
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("auth/" + nameof(AdminCheck))]
    public string AdminCheck()
    {
        return "You are an admin";  
    }
    
    private string CurrentUserId()
        => User.FindFirstValue(JwtRegisteredClaimNames.Sub)!;

    private CookieOptions CookieSettings(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = configuration.GetValue<bool>("Auth:CookieSecure", !environment.IsDevelopment()),
        SameSite = SameSiteMode.Strict,
        Expires = expires
    };
}