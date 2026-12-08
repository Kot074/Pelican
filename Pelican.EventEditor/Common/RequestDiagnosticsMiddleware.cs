using System.Diagnostics;

namespace Pelican.EventEditor.Common;

/// <summary>
/// Records one safe completion event for every HTTP request, including middleware rejections.
/// </summary>
public sealed class RequestDiagnosticsMiddleware(
    RequestDelegate next,
    ILogger<RequestDiagnosticsMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
        context.Items["CorrelationId"] = traceId;
        var started = Stopwatch.GetTimestamp();
        Exception? failure = null;

        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            failure = exception;
            throw;
        }
        finally
        {
            var elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            var route = context.GetEndpoint() is RouteEndpoint endpoint
                ? endpoint.RoutePattern.RawText ?? "unmatched"
                : ResolveSafeRoute(context.Request.Path);

            var statusCode = context.Response.StatusCode;

            if (failure is not null)
            {
                logger.LogError(
                    "API request failed: {Method} {Route} StatusCode={StatusCode} ElapsedMs={ElapsedMs} TraceId={TraceId} ErrorType={ErrorType}",
                    context.Request.Method,
                    route,
                    statusCode,
                    elapsedMs,
                    traceId,
                    failure.GetType().Name);
            }
            else if (statusCode >= StatusCodes.Status500InternalServerError)
            {
                logger.LogError(
                    "API request completed with server error: {Method} {Route} StatusCode={StatusCode} ElapsedMs={ElapsedMs} TraceId={TraceId}",
                    context.Request.Method,
                    route,
                    statusCode,
                    elapsedMs,
                    traceId);
            }
            else if (statusCode >= StatusCodes.Status400BadRequest)
            {
                logger.LogWarning(
                    "API request rejected: {Method} {Route} StatusCode={StatusCode} ElapsedMs={ElapsedMs} TraceId={TraceId}",
                    context.Request.Method,
                    route,
                    statusCode,
                    elapsedMs,
                    traceId);
            }
            else
            {
                logger.LogInformation(
                    "API request completed: {Method} {Route} StatusCode={StatusCode} ElapsedMs={ElapsedMs} TraceId={TraceId}",
                    context.Request.Method,
                    route,
                    statusCode,
                    elapsedMs,
                    traceId);
            }
        }
    }

    private static string ResolveSafeRoute(PathString path)
    {
        var value = path.Value ?? string.Empty;
        if (string.Equals(value, "/api/info", StringComparison.OrdinalIgnoreCase))
        {
            return "api/info";
        }

        if (value.StartsWith("/api/info/logs/", StringComparison.OrdinalIgnoreCase))
        {
            return "api/info/logs/{date}";
        }

        return "unmatched";
    }
}