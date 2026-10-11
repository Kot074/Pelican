using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pelican.Banners.DTOs;
using Pelican.Banners.Services.AuthService;
using Serilog;

namespace Pelican.Banners.Common;

/// <summary>
/// Middleware для валидации JWT токена
/// </summary>
public class JwtAuthorizationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IJwtValidationService _jwtValidationService;
    private readonly Serilog.ILogger _logger;

    public JwtAuthorizationMiddleware(
        RequestDelegate next,
        IJwtValidationService jwtValidationService,
        Serilog.ILogger logger)
    {
        _next = next;
        _jwtValidationService = jwtValidationService;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;
        var correlationId = context.Items["CorrelationId"]?.ToString() ?? "unknown";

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
            _logger.Warning("[{CorrelationId}] Authorization header is missing for {Path}", correlationId, path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Authorization header is missing" });
            return;
        }

        var token = ExtractToken(authorizationHeader);
        if (string.IsNullOrEmpty(token))
        {
            _logger.Warning("[{CorrelationId}] Invalid authorization header format for {Path}", correlationId, path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Invalid authorization header format" });
            return;
        }

        var userDto = await _jwtValidationService.ValidateTokenAsync(token);
        if (userDto == null)
        {
            _logger.Warning("[{CorrelationId}] JWT token validation failed for {Path}", correlationId, path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Unauthorized" });
            return;
        }

        _logger.Information("[{CorrelationId}] User authenticated: {UserId} ({UserName})", 
            correlationId, userDto.UserId, userDto.Name);

        context.Items["UserId"] = userDto.UserId;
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
