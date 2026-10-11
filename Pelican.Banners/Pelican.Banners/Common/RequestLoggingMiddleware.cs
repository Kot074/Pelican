using Microsoft.Extensions.Primitives;
using Serilog;
using Serilog.Events;

namespace Pelican.Banners.Common;

/// <summary>
/// Middleware для логирования HTTP запросов и ответов
/// </summary>
public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly Serilog.ILogger _logger;

    public RequestLoggingMiddleware(RequestDelegate next, Serilog.ILogger logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var startTime = DateTime.UtcNow;
        var correlationId = context.Request.Headers.TryGetValue("X-Correlation-ID", out StringValues values) ? values.ToString() : Guid.NewGuid().ToString("N")[..8];
        
        // Добавляем correlation ID в контекст и ответ
        context.Items["CorrelationId"] = correlationId;
        context.Response.Headers["X-Correlation-ID"] = correlationId;

        // Логируем входящий запрос
        Log.ForContext("CorrelationId", correlationId).Information(
            "{Method} {Path} by {User}", 
            context.Request.Method, 
            context.Request.Path, 
            context.User.Identity?.Name ?? "Anonymous");

        try
        {
            // Сохраняем тело ответа для логирования
            var originalResponseBody = context.Response.Body;
            using var responseBody = new System.IO.MemoryStream();
            context.Response.Body = responseBody;

            await _next(context);

            // Логируем исходящий ответ
            var duration = DateTime.UtcNow - startTime;
            var status = context.Response.StatusCode;
            
            Log.ForContext("CorrelationId", correlationId).Information(
                "{Method} {Path} responded {StatusCode} in {Duration:F0}ms",
                context.Request.Method,
                context.Request.Path,
                status,
                duration.TotalMilliseconds);

            // Копируем тело ответа обратно
            responseBody.Seek(0, System.IO.SeekOrigin.Begin);
            await responseBody.CopyToAsync(originalResponseBody);
            
            context.Response.Body = originalResponseBody;
        }
        catch (Exception ex)
        {
            // Логируем ошибки
            var duration = DateTime.UtcNow - startTime;
            Log.ForContext("CorrelationId", correlationId).Error(
                ex,
                "{Method} {Path} failed after {Duration:F0}ms",
                context.Request.Method,
                context.Request.Path,
                duration.TotalMilliseconds);

            throw;
        }
    }
}
