using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Net.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Pelican.Users.Common;
using Pelican.Users.DTOs;
using Pelican.Users.Models;
using Pelican.Users.Services.ProxyDataService;

namespace Pelican.Users.Services.AuthService;

public class AuthService : IAuthService
{
    private readonly IProxyDataService _proxyDataService;
    private readonly JwtSettings _jwtSettings;

    public AuthService(IProxyDataService proxyDataService, IOptions<JwtSettings> jwtSettings)
    {
        _proxyDataService = proxyDataService;
        _jwtSettings = jwtSettings.Value;
    }

    public async Task<LoginResponse?> AuthenticateAsync(string phone, string password)
    {
        var credentials = await _proxyDataService.GetCredentialsAsync(phone);
        if (credentials is null || credentials.PasswordHash != PasswordHasher.Hash(password)) return null;
        var user = new User
        {
            Id = credentials.Id, Name = credentials.Name, LastName = credentials.LastName,
            Patronymic = credentials.Patronymic, Email = credentials.Email, Phone = credentials.Phone,
            Birthday = credentials.Birthday, PasswordHash = credentials.PasswordHash, Role = credentials.Role,
            CreatedAt = credentials.CreatedAt, UpdatedAt = credentials.UpdatedAt
        };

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

    public Task<string> GenerateTokenAsync(User user)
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

        return Task.FromResult(new JwtSecurityTokenHandler().WriteToken(token));
    }

    public async Task<CurrentUserDto?> GetCurrentUserAsync(Guid userId)
    {
        var storedUser = await _proxyDataService.GetUserAsync(userId);
        var user = storedUser is null ? null : ToUser(storedUser);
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
        var now = DateTime.UtcNow;
        var token = Convert.ToBase64String(Guid.NewGuid().ToByteArray());
        var stored = await _proxyDataService.CreateRefreshTokenAsync(new ProxyCreateRefreshTokenRequest(
            Guid.NewGuid(), userId, token, userId.ToString(), now.AddDays(_jwtSettings.RefreshExpirationDays), now));
        return stored.Token;
    }

    public async Task<RefreshResponse> RefreshTokenAsync(string accessToken, string refreshToken)
    {
        var jwtHandler = new JwtSecurityTokenHandler();
        ClaimsPrincipal principal;
        try
        {
            principal = jwtHandler.ValidateToken(accessToken, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = _jwtSettings.Issuer,
                ValidateAudience = true,
                ValidAudience = _jwtSettings.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret)),
                ValidateLifetime = false,
                LifetimeValidator = (notBefore, _, _, _) =>
                    !notBefore.HasValue || notBefore.Value <= DateTime.UtcNow,
                ClockSkew = TimeSpan.Zero,
                RoleClaimType = ClaimTypes.Role,
                NameClaimType = ClaimTypes.Name
            }, out var validatedToken);
            if (validatedToken is not JwtSecurityToken jwtToken || jwtToken.Header.Alg != SecurityAlgorithms.HmacSha256)
                throw new SecurityTokenException("Invalid access token");
        }
        catch (SecurityTokenException exception)
        {
            throw new UnauthorizedAccessException("Invalid access token", exception);
        }
        catch (ArgumentException exception)
        {
            throw new UnauthorizedAccessException("Invalid access token", exception);
        }

        var userId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userId, out var parsedUserId)) throw new UnauthorizedAccessException("Invalid access token");

        var expectedRoleClaim = principal.FindFirst(ClaimTypes.Role)?.Value;
        var now = DateTime.UtcNow;
        var replacement = new ProxyCreateRefreshTokenRequest(
            Guid.NewGuid(), parsedUserId, Convert.ToBase64String(Guid.NewGuid().ToByteArray()), parsedUserId.ToString(),
            now.AddDays(_jwtSettings.RefreshExpirationDays), now);
        var rotation = await _proxyDataService.RotateRefreshTokenAsync(
            new ProxyRefreshRotationRequest(refreshToken, expectedRoleClaim ?? string.Empty, parsedUserId, replacement));
        if (rotation.RoleChanged) throw new UnauthorizedAccessException("Role changed, please login again");
        if (!rotation.Rotated || rotation.RefreshToken is null || rotation.User is null || rotation.User.Id != parsedUserId)
            throw new UnauthorizedAccessException("Invalid refresh token");
        var rotatedToken = rotation.RefreshToken;
        var user = ToUser(rotation.User);
        var newAccessToken = await GenerateTokenAsync(user);

        return new RefreshResponse
        {
            Token = newAccessToken,
            RefreshToken = rotatedToken.Token,
            ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtSettings.AccessExpirationMinutes)
        };
    }

    public Task RevokeRefreshTokenAsync(string refreshToken) => _proxyDataService.RevokeRefreshTokenAsync(refreshToken);

    private static User ToUser(ProxyUserDto user) => new()
    {
        Id = user.Id, Name = user.Name, LastName = user.LastName, Patronymic = user.Patronymic,
        Email = user.Email, Phone = user.Phone, Birthday = user.Birthday, Role = user.Role,
        CreatedAt = user.CreatedAt, UpdatedAt = user.UpdatedAt
    };
}
