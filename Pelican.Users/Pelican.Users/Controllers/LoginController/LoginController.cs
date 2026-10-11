using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pelican.Users.Common;
using Pelican.Users.DTOs;
using Pelican.Users.Services.AuditService;
using Pelican.Users.Services.AuthService;

namespace Pelican.Users.Controllers.LoginController;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class LoginController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IAuditLogger _auditLogger;

    public LoginController(IAuthService authService, IAuditLogger auditLogger)
    {
        _authService = authService;
        _auditLogger = auditLogger;
    }

    [HttpPost]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        var normalizedPhone = PhoneNormalizer.Normalize(request.Phone);
        var response = await _authService.AuthenticateAsync(normalizedPhone, request.Password);
        if (response == null)
        {
            _auditLogger.LogUserAction(Guid.Empty, "LOGIN_FAILED", Guid.Empty, $"Phone: {request.Phone}");
            return Unauthorized();
        }

        _auditLogger.LogUserAction(response.UserId, "LOGIN_SUCCESS", response.UserId);
        return Ok(response);
    }

    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserDto>> GetCurrentUser()
    {
        var userId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
        var response = await _authService.GetCurrentUserAsync(userId);
        if (response == null) return Unauthorized();
        return Ok(response);
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<RefreshResponse>> Refresh([FromBody] RefreshRequest request)
    {
        try
        {
            var response = await _authService.RefreshTokenAsync(request.Token, request.RefreshToken);
            return Ok(response);
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized("Invalid or expired token");
        }
    }
}
