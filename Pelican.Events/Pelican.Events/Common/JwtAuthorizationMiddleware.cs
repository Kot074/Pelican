using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Services;

namespace Pelican.Events.Common;

/// <summary>
/// Middleware для валидации JWT токена
/// </summary>
public class JwtAuthorizationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IJwtValidationService _jwtValidationService;
    private readonly ILogger<JwtAuthorizationMiddleware> _logger;

    public JwtAuthorizationMiddleware(
        RequestDelegate next,
        IJwtValidationService jwtValidationService,
        ILogger<JwtAuthorizationMiddleware> logger)
    {
        _next = next;
        _jwtValidationService = jwtValidationService;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;

        // Пропускаем публичные endpoints
        if (path.StartsWith("/api/info", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        // Пропускаем preflight CORS запросы
        if (context.Request.Method == "OPTIONS")
        {
            await _next(context);
            return;
        }

        var authorizationHeader = context.Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(authorizationHeader))
        {
            _logger.LogWarning("Authorization header is missing for {Path}", path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Authorization header is missing" });
            return;
        }

        var token = ExtractToken(authorizationHeader);
        if (string.IsNullOrEmpty(token))
        {
            _logger.LogWarning("Invalid authorization header format for {Path}", path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Invalid authorization header format" });
            return;
        }

        var userDto = await _jwtValidationService.ValidateTokenAsync(token);
        if (userDto == null)
        {
            _logger.LogWarning("JWT token validation failed for {Path}", path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Unauthorized" });
            return;
        }

        _logger.LogInformation("User authenticated: {UserId} ({UserName})", userDto.UserId, userDto.Name);

        context.Items["UserId"] = userDto.UserId.ToString();
        context.Items["UserName"] = userDto.Name;
        context.Items["UserLastName"] = userDto.LastName;
        context.Items["UserPatronymic"] = userDto.Patronymic;
        context.Items["UserPhone"] = userDto.Phone;
        context.Items["UserRole"] = userDto.Role;

        await _next(context);
    }

    private string? ExtractToken(string authorizationHeader)
    {
        if (authorizationHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return authorizationHeader.Substring(7).Trim();
        }
        return null;
    }
}
