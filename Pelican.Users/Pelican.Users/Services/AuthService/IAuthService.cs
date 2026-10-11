using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Pelican.Users.Common;
using Pelican.Users.Data;
using Pelican.Users.DTOs;
using Pelican.Users.Models;

namespace Pelican.Users.Services.AuthService;

public interface IAuthService
{
    Task<LoginResponse?> AuthenticateAsync(string phone, string password);
    Task<string> GenerateTokenAsync(User user);
    Task<CurrentUserDto?> GetCurrentUserAsync(Guid userId);
    Task<RefreshResponse> RefreshTokenAsync(string accessToken, string refreshToken);
    Task RevokeRefreshTokenAsync(string refreshToken);
}
