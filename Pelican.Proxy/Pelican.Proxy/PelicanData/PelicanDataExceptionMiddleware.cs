using Microsoft.AspNetCore.Mvc;

namespace Pelican.Proxy.PelicanData;

public sealed class PelicanDataExceptionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (PelicanDataConflictException exception)
        {
            await WriteProblemAsync(context, StatusCodes.Status409Conflict, "Storage conflict", exception.Message);
        }
        catch (InvalidOperationException exception) when (exception.Message == "Cannot delete the last administrator.")
        {
            await WriteProblemAsync(context, StatusCodes.Status409Conflict, "Operation rejected", exception.Message);
        }
        catch (KeyNotFoundException exception)
        {
            await WriteProblemAsync(context, StatusCodes.Status404NotFound, "Storage item not found", exception.Message);
        }
        catch (PelicanDataValidationException exception)
        {
            await WriteProblemAsync(context, StatusCodes.Status400BadRequest, "Invalid storage request", exception.Message);
        }
    }

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string title, string detail)
    {
        if (context.Response.HasStarted) throw new InvalidOperationException("Cannot write a storage problem after the response started.");
        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Type = "about:blank"
        }, options: null, contentType: "application/problem+json", cancellationToken: context.RequestAborted);
    }
}