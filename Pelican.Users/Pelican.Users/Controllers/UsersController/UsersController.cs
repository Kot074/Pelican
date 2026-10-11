using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pelican.Users.DTOs;
using Pelican.Users.Services.AuditService;
using Pelican.Users.Services.UserService;

namespace Pelican.Users.Controllers.UsersController;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly IAuditLogger _auditLogger;

    public UsersController(IUserService userService, IAuditLogger auditLogger)
    {
        _userService = userService;
        _auditLogger = auditLogger;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<UserDto>>> GetAll()
    {
        var users = await _userService.GetAllAsync();
        return Ok(users);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<UserDto>> GetById(Guid id)
    {
        var user = await _userService.GetByIdAsync(id);
        if (user == null) return NotFound();
        return Ok(user);
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create([FromBody] CreateUserRequest request)
    {
        var user = await _userService.CreateAsync(request);
        var actorId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
        _auditLogger.LogUserAction(actorId, "CREATED", user.Id);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<UserDto>> Update(Guid id, [FromBody] UpdateUserRequest request)
    {
        var actorId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
        var user = await _userService.UpdateAsync(id, request, actorId);
        if (user == null) return NotFound();
        _auditLogger.LogUserAction(actorId, "UPDATED", id);
        return Ok(user);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var actorId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
        var user = await _userService.GetByIdAsync(id);
        if (user == null) return NotFound();
        var deleted = await _userService.DeleteAsync(id, actorId);
        if (!deleted) return NotFound();
        _auditLogger.LogUserAction(actorId, "DELETED", id);
        return NoContent();
    }
}
