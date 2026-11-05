using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Pelican.Proxy.PelicanData;
using ILogger = Serilog.ILogger;

namespace Pelican.Proxy.Common;

/// <summary>
/// Middleware для валидации JWT токена
/// </summary>
public sealed class JwtAuthorizationMiddleware(
    RequestDelegate next,
    IConfiguration configuration,
    ILogger logger)
{
    private const string ServiceHeader = "X-Pelican-Service-Key";
    private readonly ILogger _logger = logger.ForContext<JwtAuthorizationMiddleware>();

    public async Task InvokeAsync(HttpContext context, IPelicanDataStorage storage)
    {
        var path = context.Request.Path.Value?.TrimEnd('/').ToLowerInvariant() ?? string.Empty;

        // Только базовый health/info endpoint доступен без авторизации.
        if (HttpMethods.IsGet(context.Request.Method)
            && string.Equals(path.TrimEnd('/'), "/api/info", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        if (path.StartsWith("/api/pelican-data/", StringComparison.Ordinal))
        {
            if (IsInternalRoute(context.Request.Method, path))
            {
                if (!ValidateServiceKey(context.Request.Headers[ServiceHeader].ToString()))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
                await next(context);
                return;
            }

            if (!await ValidateUserTokenAsync(context)) return;
            if (path.StartsWith("/api/pelican-data/users", StringComparison.Ordinal)
                && !string.Equals(context.Items["UserRole"]?.ToString(), "Admin", StringComparison.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            await next(context);
            return;
        }

        // Извлекаем токен из заголовка Authorization
        if (await ValidateUserTokenAsync(context)) await next(context);
    }

    private async Task<bool> ValidateUserTokenAsync(HttpContext context)
    {
        var authorization = context.Request.Headers.Authorization.ToString();
        if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return false;
        }

        try
        {
            var settings = configuration.GetSection("JwtSettings");
            var secret = settings["Secret"];
            var issuer = settings["Issuer"];
            var audience = settings["Audience"];
            if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
            {
                _logger.Error("JWT validation is not configured");
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return false;
            }

            var principal = new JwtSecurityTokenHandler().ValidateToken(authorization[7..].Trim(), new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = true,
                ValidAudience = audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                RoleClaimType = ClaimTypes.Role,
                NameClaimType = ClaimTypes.Name
            }, out _);

            if (!Guid.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return false;
            }

            var user = await context.RequestServices.GetRequiredService<IPelicanDataStorage>()
                .GetActiveUserAsync(userId, context.RequestAborted);
            if (user is null)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return false;
            }

            var identity = new ClaimsIdentity(principal.Claims, "PelicanJwt", ClaimTypes.Name, ClaimTypes.Role);
            var originalRoleClaim = identity.FindFirst(ClaimTypes.Role);
            if (originalRoleClaim is not null) identity.RemoveClaim(originalRoleClaim);
            identity.AddClaim(new Claim(ClaimTypes.Role, user.Role));
            context.User = new ClaimsPrincipal(identity);
            context.Items["UserId"] = user.Id;
            context.Items["UserRole"] = user.Role;
            return true;
        }
        catch (SecurityTokenException)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return false;
        }
        catch (ArgumentException)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return false;
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.Error(exception, "JWT subject lookup failed");
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return false;
        }
    }

    private bool ValidateServiceKey(string supplied)
    {
        var configured = configuration["ServiceAuthentication:Key"];
        if (string.IsNullOrEmpty(configured) || string.IsNullOrEmpty(supplied)) return false;
        var expected = Encoding.UTF8.GetBytes(configured);
        var actual = Encoding.UTF8.GetBytes(supplied);
        return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private static bool IsInternalRoute(string method, string path) =>
        (HttpMethods.IsPost(method) && path is "/api/pelican-data/users/credentials" or "/api/pelican-data/users/admin-exists" or "/api/pelican-data/users/seed" or "/api/pelican-data/users/bootstrap-admin")
        || (HttpMethods.IsPost(method) && path is "/api/pelican-data/refresh-tokens"
            or "/api/pelican-data/refresh-tokens/revoke" or "/api/pelican-data/refresh-tokens/rotate")
        || (HttpMethods.IsPost(method) && path == "/api/pelican-data/refresh-tokens/lookup");
}
