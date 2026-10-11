using Serilog;

namespace Pelican.Banners.Common;

/// <summary>
/// Middleware для глобальной обработки и логирования ошибок
/// </summary>
public class ErrorHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly Serilog.ILogger _logger;

    public ErrorHandlingMiddleware(RequestDelegate next, Serilog.ILogger logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private static async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var statusCode = GetStatusCode(exception);
        var message = GetErrorMessage(exception);

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = statusCode;

        var result = new
        {
            error = message,
            status = statusCode
        };

        // Логгируем ошибку с деталями
        if (statusCode >= 500)
        {
            Console.Error.WriteLine($"ERROR: {exception}");
        }

        await context.Response.WriteAsJsonAsync(result);
    }

    private static int GetStatusCode(Exception exception)
    {
        return exception switch
        {
            System.Net.Http.HttpRequestException => 502,
            ArgumentException => 400,
            UnauthorizedAccessException => 401,
            InvalidOperationException => 400,
            _ => 500
        };
    }

    private static string GetErrorMessage(Exception exception)
    {
        return exception switch
        {
            System.Net.Http.HttpRequestException ex => $"Service unavailable: {ex.Message}",
            ArgumentException ex => $"Bad request: {ex.Message}",
            UnauthorizedAccessException ex => $"Unauthorized: {ex.Message}",
            InvalidOperationException ex => $"Invalid operation: {ex.Message}",
            _ => $"Internal server error: {exception.Message}"
        };
    }
}
