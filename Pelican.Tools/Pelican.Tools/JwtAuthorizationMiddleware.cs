using System.Net.Http.Headers;

namespace Pelican.Tools;

/// <summary>
/// Validates the caller's bearer token through Pelican.Users for all non-Info API routes.
/// </summary>
public sealed class JwtAuthorizationMiddleware(RequestDelegate next, IHttpClientFactory httpClientFactory, ILogger<JwtAuthorizationMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) ||
            context.Request.Path.StartsWithSegments("/api/info", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var authorization) ||
            !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(authorization.Parameter))
        {
            await WriteUnauthorizedAsync(context);
            return;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Login/me");
            request.Headers.Authorization = authorization;
            using var response = await httpClientFactory.CreateClient("UsersService").SendAsync(request, context.RequestAborted);
            if (!response.IsSuccessStatusCode)
            {
                await WriteUnauthorizedAsync(context);
                return;
            }
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Unable to validate bearer token with Pelican.Users");
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(new { error = "Authorization service unavailable" }, context.RequestAborted);
            return;
        }

        await next(context);
    }

    private static async Task WriteUnauthorizedAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = "Unauthorized" }, context.RequestAborted);
    }
}