using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Pelican.Users.Common;
using Pelican.Users.Data;
using Pelican.Users.DTOs;
using Pelican.Users.Models;

namespace Pelican.Users.Services.AuthService;

public class AuthService : IAuthService
{
    private readonly ApplicationDbContext _context;
    private readonly JwtSettings _jwtSettings;

    public AuthService(ApplicationDbContext context, IOptions<JwtSettings> jwtSettings)
    {
        _context = context;
        _jwtSettings = jwtSettings.Value;
    }

    public async Task<LoginResponse?> AuthenticateAsync(string phone, string password)
    {
        var hash = PasswordHasher.Hash(password);
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Phone == phone && u.PasswordHash == hash);

        if (user == null) return null;

        var token = await GenerateTokenAsync(user);
        var refreshToken = await GenerateAndSaveRefreshTokenAsync(user.Id);

        return new LoginResponse
        {
            Token = token,
            RefreshToken = refreshToken,
            ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtSettings.AccessExpirationMinutes),
            UserId = user.Id,
            Phone = user.Phone,
            Role = user.Role,
            Name = user.Name,
            LastName = user.LastName,
            Patronymic = user.Patronymic
        };
    }

    public async Task<string> GenerateTokenAsync(User user)
    {
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Phone),
            new(ClaimTypes.Role, user.Role)
        };

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.AccessExpirationMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<CurrentUserDto?> GetCurrentUserAsync(Guid userId)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null) return null;

        return new CurrentUserDto
        {
            UserId = user.Id,
            Phone = user.Phone,
            Role = user.Role,
            Name = user.Name,
            LastName = user.LastName,
            Patronymic = user.Patronymic
        };
    }

    private async Task<string> GenerateAndSaveRefreshTokenAsync(Guid userId)
    {
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            UserIdRef = userId.ToString(),
            Token = Convert.ToBase64String(Guid.NewGuid().ToByteArray()),
            ExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshExpirationDays),
            CreatedAt = DateTime.UtcNow
        };

        _context.RefreshTokens.Add(refreshToken);
        await _context.SaveChangesAsync();

        return refreshToken.Token;
    }

    public async Task<RefreshResponse> RefreshTokenAsync(string accessToken, string refreshToken)
    {
        var jwtHandler = new JwtSecurityTokenHandler();
        var jwtToken = jwtHandler.ReadJwtToken(accessToken);
        var userId = jwtToken.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userId))
            throw new UnauthorizedAccessException("Invalid access token");

        var user = await _context.Users.FindAsync(Guid.Parse(userId));
        if (user == null)
            throw new UnauthorizedAccessException("User not found");

        var storedRefreshToken = await _context.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.Token == refreshToken &&
                rt.ExpiresAt > DateTime.UtcNow && rt.RevokedAt == DateTime.MinValue);

        if (storedRefreshToken == null)
            throw new UnauthorizedAccessException("Invalid refresh token");

        if (storedRefreshToken.UserId != user.Id)
            throw new UnauthorizedAccessException("Refresh token does not match user");

        var currentRole = user.Role;
        var expectedRoleClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Role)?.Value;

        if (currentRole != expectedRoleClaim)
        {
            storedRefreshToken.RevokedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            throw new UnauthorizedAccessException("Role changed, please login again");
        }

        await RevokeRefreshTokenAsync(refreshToken);

        var newAccessToken = await GenerateTokenAsync(user);
        var newRefreshToken = await GenerateAndSaveRefreshTokenAsync(user.Id);

        return new RefreshResponse
        {
            Token = newAccessToken,
            RefreshToken = newRefreshToken,
            ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtSettings.AccessExpirationMinutes)
        };
    }

    public async Task RevokeRefreshTokenAsync(string refreshToken)
    {
        var token = await _context.RefreshTokens.FirstOrDefaultAsync(rt => rt.Token == refreshToken);
        if (token != null)
        {
            token.RevokedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
    }
}
