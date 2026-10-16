using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Pelican.Tools;

/// <summary>
/// Writes safe structured diagnostics for API actions without logging credentials or arbitrary request bodies.
/// </summary>
public sealed class ApiDiagnosticsActionFilter(ILogger<ApiDiagnosticsActionFilter> logger) : IAsyncActionFilter
{
    private static readonly HashSet<string> SafeParameterNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "id", "yearId", "protocolId", "date", "state", "year", "title"
    };

    public int Order => -3000;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        var traceId = Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;
        var routeTemplate = context.ActionDescriptor.AttributeRouteInfo?.Template ?? "unmatched";
        var operation = $"{httpContext.Request.Method} /{routeTemplate.TrimStart('/')}";
        var parameters = GetSafeParameters(context.ActionArguments);
        var timer = Stopwatch.StartNew();

        logger.LogInformation(
            "API operation started: {Operation} TraceId={TraceId} Parameters={@Parameters}",
            operation,
            traceId,
            parameters);

        if (!context.ModelState.IsValid)
        {
            logger.LogWarning(
                "API request validation failed: {Operation} TraceId={TraceId} ErrorCount={ErrorCount} Fields={@Fields}",
                operation,
                traceId,
                context.ModelState.ErrorCount,
                context.ModelState.Where(entry => entry.Value?.Errors.Count > 0).Select(entry => entry.Key).ToArray());
        }

        var executed = await next();
        timer.Stop();
        var statusCode = GetStatusCode(executed);

        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            logger.LogError(
                executed.Exception,
                "API operation failed with exception: {Operation} TraceId={TraceId} StatusCode={StatusCode} ElapsedMs={ElapsedMs}",
                operation,
                traceId,
                statusCode,
                timer.ElapsedMilliseconds);
            return;
        }

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(
                "API operation failed: {Operation} TraceId={TraceId} StatusCode={StatusCode} ElapsedMs={ElapsedMs}",
                operation,
                traceId,
                statusCode,
                timer.ElapsedMilliseconds);
        }
        else if (statusCode >= StatusCodes.Status400BadRequest)
        {
            logger.LogWarning(
                "API operation rejected: {Operation} TraceId={TraceId} StatusCode={StatusCode} ElapsedMs={ElapsedMs}",
                operation,
                traceId,
                statusCode,
                timer.ElapsedMilliseconds);
        }
        else
        {
            logger.LogInformation(
                "API operation completed: {Operation} TraceId={TraceId} StatusCode={StatusCode} ElapsedMs={ElapsedMs}",
                operation,
                traceId,
                statusCode,
                timer.ElapsedMilliseconds);
        }
    }

    private static Dictionary<string, object?> GetSafeParameters(IDictionary<string, object?> arguments)
    {
        var safeParameters = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        foreach (var (name, value) in arguments)
        {
            if (value is IFormFile file)
            {
                safeParameters[$"{name}FileSize"] = file.Length;
                var extension = Path.GetExtension(file.FileName);
                safeParameters[$"{name}FileExtension"] = extension.Length <= 16 ? extension : "[omitted]";
            }
            else if (SafeParameterNames.Contains(name) && IsSafeScalar(value))
            {
                safeParameters[name + "Length"] = value is string text ? text.Length : null;
                if (value is not string)
                {
                    safeParameters[name] = value;
                    safeParameters.Remove(name + "Length");
                }
            }
            else if (value is System.Collections.ICollection collection && name.Contains("protocol", StringComparison.OrdinalIgnoreCase))
            {
                safeParameters[$"{name}Count"] = collection.Count;
            }
        }

        return safeParameters;
    }

    private static bool IsSafeScalar(object? value) =>
        value is null || value is string || value is int || value is long || value is short || value is DateTime || value is Guid;

    private static int GetStatusCode(ActionExecutedContext context) =>
        context.Result is IStatusCodeActionResult result && result.StatusCode.HasValue
            ? result.StatusCode.Value
            : context.HttpContext.Response.StatusCode;
}