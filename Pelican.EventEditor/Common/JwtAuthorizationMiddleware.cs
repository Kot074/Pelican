using System.Net.Http.Headers;

namespace Pelican.EventEditor.Common;

/// <summary>
/// Middleware для валидации JWT токена
/// </summary>
public sealed class JwtAuthorizationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<JwtAuthorizationMiddleware> _logger;

    public JwtAuthorizationMiddleware(
        RequestDelegate next,
        IHttpClientFactory httpClientFactory,
        ILogger<JwtAuthorizationMiddleware> logger)
    {
        _next = next;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Method.Equals(HttpMethods.Get, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(context.Request.Path.Value, "/api/info", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var authorization) ||
            !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(authorization.Parameter))
        {
            _logger.LogWarning(
                "Request authorization rejected because bearer credentials are missing or malformed TraceId={TraceId}",
                System.Diagnostics.Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
            await WriteUnauthorizedAsync(context);
            return;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Login/me");
            request.Headers.Authorization = authorization;
            using var response = await _httpClientFactory.CreateClient("UsersService")
                .SendAsync(request, context.RequestAborted);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Pelican.Users token validation failed with status {StatusCode} TraceId={TraceId}",
                    (int)response.StatusCode,
                    System.Diagnostics.Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
                await WriteUnauthorizedAsync(context);
                return;
            }
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            _logger.LogError(
                "Pelican.Users token validation failed with category Timeout and type {ErrorType} TraceId={TraceId}",
                exception.GetType().Name,
                System.Diagnostics.Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(
                new { error = "Authorization service unavailable" },
                context.RequestAborted);
            return;
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError("Unable to validate bearer token with Pelican.Users; error category HttpRequest, type {ErrorType}, TraceId={TraceId}",
                exception.GetType().Name,
                System.Diagnostics.Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(
                new { error = "Authorization service unavailable" },
                context.RequestAborted);
            return;
        }

        await _next(context);
    }

    private static async Task WriteUnauthorizedAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = "Unauthorized" }, context.RequestAborted);
    }
}
