using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.PelicanData;

namespace Pelican.Proxy.Email;

internal sealed class EmailAttempt
{
    public Guid Id { get; set; }
    public string Scope { get; set; } = null!;
    public DateTime StartedAt { get; set; }
    public int? StatusCode { get; set; }
    public string? ResponseBody { get; set; }
}

internal sealed class EmailAttemptFilter(PelicanDataDbContext database) : IAsyncActionFilter
{
    internal const string HeaderName = "Idempotency-Key";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!context.HttpContext.User.IsInRole("Admin"))
        {
            context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
            return;
        }

        var receipt = context.ActionArguments.Values.OfType<PaperReceiptSendRequest>().SingleOrDefault();
        var bodyKey = receipt?.AttemptId;
        var hasHeader = context.HttpContext.Request.Headers.TryGetValue(HeaderName, out var header);
        if (!Guid.TryParse(hasHeader ? header.ToString() : bodyKey, out var id) || id == Guid.Empty)
        {
            context.Result = new BadRequestObjectResult(new
            {
                message = "Не получен идентификатор попытки отправки. Обновите страницу и повторите отправку."
            });
            return;
        }

        if (bodyKey is not null && (!Guid.TryParse(bodyKey, out var bodyId) || bodyId != id))
        {
            context.Result = new BadRequestObjectResult(new
            {
                message = "Некорректный идентификатор попытки отправки. Обновите страницу и повторите отправку."
            });
            return;
        }

        var scope = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            User = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier),
            Path = context.HttpContext.Request.Path.Value,
            Arguments = context.ActionArguments
                .Where(argument => argument.Value is PaperReceiptSendRequest or EmailTestRequest)
                .ToDictionary(argument => argument.Key, argument => argument.Value is PaperReceiptSendRequest payload
                    ? new { payload.Revision }
                    : argument.Value)
        })));

        var cancellationToken = context.HttpContext.RequestAborted;
        var existing = await database.Set<EmailAttempt>().FindAsync([id], cancellationToken);
        if (existing is not null)
        {
            context.Result = Replay(existing, scope);
            return;
        }

        var attempt = new EmailAttempt { Id = id, Scope = scope, StartedAt = DateTime.UtcNow };
        database.Add(attempt);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            database.Entry(attempt).State = EntityState.Detached;
            existing = await database.Set<EmailAttempt>().FindAsync([id], cancellationToken);
            if (existing is null) throw;
            context.Result = Replay(existing, scope);
            return;
        }

        using var operationTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        foreach (var argument in context.ActionArguments.Where(item => item.Value is CancellationToken).ToArray())
            context.ActionArguments[argument.Key] = operationTimeout.Token;

        var executed = await next();
        if (executed.Exception is not null || executed.Result is not IStatusCodeActionResult status) return;

        attempt.StatusCode = status.StatusCode;
        if (executed.Result is ObjectResult result)
            attempt.ResponseBody = JsonSerializer.Serialize(result.Value);
        await database.SaveChangesAsync(CancellationToken.None);
    }

    private static IActionResult Replay(EmailAttempt attempt, string scope)
    {
        if (attempt.Scope != scope)
            return new ConflictObjectResult(new { message = "Идентификатор уже использован для другой отправки." });

        if (attempt.StatusCode is not { } status)
        {
            var pending = DateTime.UtcNow - attempt.StartedAt < TimeSpan.FromMinutes(1);
            return new ConflictObjectResult(new
            {
                deliveryUnconfirmed = true,
                message = pending
                    ? "Отправка ещё выполняется. Проверьте результат повторно."
                    : "Результат отправки неизвестен. Письмо могло быть принято сервером."
            });
        }

        return attempt.ResponseBody is { } body
            ? new ContentResult { StatusCode = status, Content = body, ContentType = "application/json" }
            : new StatusCodeResult(status);
    }
}
