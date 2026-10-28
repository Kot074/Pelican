using Pelican.Proxy.Services.AuthService;
using ILogger = Serilog.ILogger;

namespace Pelican.Proxy.Common;

/// <summary>
/// Middleware для валидации JWT токена
/// </summary>
public class JwtAuthorizationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IJwtValidationService _jwtValidationService;
    private readonly ILogger _logger;

    public JwtAuthorizationMiddleware(
        RequestDelegate next,
        IJwtValidationService jwtValidationService,
        ILogger logger)
    {
        _next = next;
        _jwtValidationService = jwtValidationService;
        _logger = logger.ForContext<JwtAuthorizationMiddleware>();
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;

        // Только базовый health/info endpoint доступен без авторизации.
        if (HttpMethods.IsGet(context.Request.Method)
            && string.Equals(path.TrimEnd('/'), "/api/info", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        // Извлекаем токен из заголовка Authorization
        var authorizationHeader = context.Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(authorizationHeader))
        {
            _logger.Warning("Authorization header is missing");
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Authorization header is missing" });
            return;
        }

        // Извлекаем токен из формата "Bearer {token}"
        var token = ExtractToken(authorizationHeader);
        if (string.IsNullOrEmpty(token))
        {
            _logger.Warning("Invalid authorization header format");
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Invalid authorization header format" });
            return;
        }

        // Валидируем токен через Users-сервис
        var userDto = await _jwtValidationService.ValidateTokenAsync(token);
        if (userDto == null)
        {
            _logger.Warning("JWT token validation failed");
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Unauthorized" });
            return;
        }

        // Сохраняем информацию о пользователе в HttpContext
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
