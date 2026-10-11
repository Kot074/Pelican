using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Pelican.Events.Common;

/// <summary>
/// Глобальный filter для обработки ошибок валидации ModelState.
/// Возвращает ответ в формате RFC 7807 Problem Details + кастомное поле errors.
/// </summary>
public class ValidationFilterAttribute : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (!context.ModelState.IsValid)
        {
            var errors = context.ModelState
                .Where(e => e.Value?.Errors.Any() == true)
                .Select(e => new
                {
                    field = e.Key,
                    message = e.Value!.Errors.First().ErrorMessage
                })
                .ToList();

            var problemDetails = new
            {
                type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
                title = "Validation Error",
                status = 400,
                errors = errors,
                traceId = context.HttpContext.TraceIdentifier
            };

            context.Result = new BadRequestObjectResult(problemDetails);
        }
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
        // Nothing to do here
    }
}
