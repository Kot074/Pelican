using Microsoft.AspNetCore.Mvc;

namespace Pelican.Proxy.PelicanData;

[ApiController]
[Route("api/pelican-data")]
public sealed class PelicanDataController(IPelicanDataStorage storage) : ControllerBase
{
    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<PelicanUserDto>>> GetUsers(CancellationToken cancellationToken) =>
        Ok(await storage.GetUsersAsync(cancellationToken));

    [HttpGet("users/{id:guid}")]
    public async Task<ActionResult<PelicanUserDto>> GetUser(Guid id, CancellationToken cancellationToken)
    {
        var user = await storage.GetUserAsync(id, cancellationToken);
        return user is null ? NotFound() : Ok(user);
    }

    [HttpGet("users/by-email")]
    public async Task<ActionResult<PelicanUserDto>> GetByEmail([FromQuery] string email, CancellationToken cancellationToken)
    {
        var user = await storage.GetUserByEmailAsync(email, cancellationToken);
        return user is null ? NotFound() : Ok(user);
    }

    [HttpPost("users")]
    public async Task<ActionResult<PelicanUserDto>> CreateUser(CreatePelicanUserRequest request, CancellationToken cancellationToken)
    {
        var user = await storage.CreateUserAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetUser), new { id = user.Id }, user);
    }

    [HttpPut("users/{id:guid}")]
    public async Task<ActionResult<PelicanUserDto>> UpdateUser(Guid id, UpdatePelicanUserRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await storage.UpdateUserAsync(id, request, cancellationToken)); }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    [HttpDelete("users/{id:guid}")]
    public async Task<IActionResult> DeleteUser(Guid id, CancellationToken cancellationToken)
    {
        if (!await storage.DeleteUserAsync(id, cancellationToken)) return NotFound();
        return NoContent();
    }

    [HttpPost("users/credentials")]
    [Consumes("application/json")]
    public async Task<ActionResult<PelicanUserCredentialDto>> GetCredentials(CredentialLookupRequest request, CancellationToken cancellationToken)
    {
        var result = await storage.GetCredentialsAsync(request.Phone, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("users/admin-exists")]
    public async Task<ActionResult<bool>> HasAdmin(CancellationToken cancellationToken) =>
        new JsonResult(await storage.HasAdminAsync(cancellationToken));

    [HttpPost("users/seed")]
    public async Task<IActionResult> Seed(SeedPelicanUsersRequest request, CancellationToken cancellationToken)
    {
        await storage.SeedUsersAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPost("users/bootstrap-admin")]
    public async Task<IActionResult> BootstrapAdmin(BootstrapAdminRequest request, CancellationToken cancellationToken)
    {
        var created = await storage.BootstrapAdminAsync(request.Admin, cancellationToken);
        return created ? StatusCode(StatusCodes.Status201Created) : NoContent();
    }

    [HttpPost("refresh-tokens/lookup")]
    public async Task<ActionResult<PelicanRefreshTokenDto>> GetRefreshToken(RefreshTokenLookupRequest request, CancellationToken cancellationToken)
    {
        var result = await storage.GetRefreshTokenAsync(request.Token, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("refresh-tokens")]
    public async Task<ActionResult<PelicanRefreshTokenDto>> CreateRefreshToken(CreatePelicanRefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var result = await storage.CreateRefreshTokenAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("refresh-tokens/revoke")]
    public async Task<IActionResult> Revoke(RefreshTokenRevokeRequest request, CancellationToken cancellationToken)
    {
        await storage.RevokeRefreshTokenAsync(request.Token, request.RevokedAt, cancellationToken);
        return NoContent();
    }

    [HttpPost("refresh-tokens/rotate")]
    public async Task<ActionResult<PelicanRefreshRotationResult>> Rotate(RefreshTokenRotationRequest request, CancellationToken cancellationToken)
    {
        var result = await storage.RotateRefreshTokenAsync(request, cancellationToken);
        return result.Rotated || result.RoleChanged || result.UserMismatch ? Ok(result) : Unauthorized();
    }

    [HttpGet("file-names")]
    public async Task<ActionResult<IReadOnlyList<PelicanFileNameDto>>> GetFileNames(CancellationToken cancellationToken) =>
        Ok(await storage.GetFileNamesAsync(cancellationToken));

    [HttpGet("file-names/{id:int}")]
    public async Task<ActionResult<PelicanFileNameDto>> GetFileName(int id, CancellationToken cancellationToken)
    {
        var result = await storage.GetFileNameAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("file-names")]
    public async Task<ActionResult<PelicanFileNameDto>> CreateFileName(CreatePelicanFileNameRequest request, CancellationToken cancellationToken)
    {
        var result = await storage.CreateFileNameAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetFileName), new { id = result.Id }, result);
    }

    [HttpPut("file-names/{id:int}")]
    public async Task<ActionResult<PelicanFileNameDto>> UpdateFileName(int id, UpdatePelicanFileNameRequest request, CancellationToken cancellationToken)
    {
        var result = await storage.UpdateFileNameAsync(id, request, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpDelete("file-names/{id:int}")]
    public async Task<IActionResult> DeleteFileName(int id, CancellationToken cancellationToken)
    {
        return await storage.DeleteFileNameAsync(id, cancellationToken) ? NoContent() : NotFound();
    }

}

public sealed record CredentialLookupRequest(string Phone);
public sealed record RefreshTokenRevokeRequest(string Token, DateTime RevokedAt);