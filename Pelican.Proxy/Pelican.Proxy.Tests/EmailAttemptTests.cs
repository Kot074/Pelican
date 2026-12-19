using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.Email;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class EmailAttemptTests
{
    [Fact]
    public async Task ReplaysAcceptedAttemptAcrossRequestsAndRejectsChangedPayload()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        var id = Guid.NewGuid();
        var user = Guid.NewGuid();
        await using (var database = new PelicanDataDbContext(options))
        {
            await database.Database.EnsureCreatedAsync();
            var initial = Request(id, user, "test@example.com");
            using var disconnect = new CancellationTokenSource();
            initial.HttpContext.RequestAborted = disconnect.Token;
            var filter = new EmailAttemptFilter(database);
            await filter.OnActionExecutionAsync(initial, async () =>
            {
                disconnect.Cancel();
                Assert.False(Assert.IsType<CancellationToken>(initial.ActionArguments["cancellationToken"]).IsCancellationRequested);
                await using var concurrentDatabase = new PelicanDataDbContext(options);
                var concurrent = Request(id, user, "test@example.com");
                await new EmailAttemptFilter(concurrentDatabase).OnActionExecutionAsync(concurrent, UnexpectedSend);
                Assert.IsType<ConflictObjectResult>(concurrent.Result);
                return new ActionExecutedContext(initial, [], initial.Controller)
                {
                    Result = new NoContentResult()
                };
            });
        }

        await using var replayDatabase = new PelicanDataDbContext(options);
        var replay = new EmailAttemptFilter(replayDatabase);
        var identical = Request(id, user, "test@example.com");
        await replay.OnActionExecutionAsync(identical, UnexpectedSend);
        Assert.Equal(204, Assert.IsType<StatusCodeResult>(identical.Result).StatusCode);

        var changed = Request(id, user, "other@example.com");
        await replay.OnActionExecutionAsync(changed, UnexpectedSend);
        Assert.IsType<ConflictObjectResult>(changed.Result);

        var otherUser = Request(id, Guid.NewGuid(), "test@example.com");
        await replay.OnActionExecutionAsync(otherUser, UnexpectedSend);
        Assert.IsType<ConflictObjectResult>(otherUser.Result);
    }

    [Fact]
    public async Task ReplaysHeaderOnlyReceiptAttemptUsingBodyKeyAndRejectsMismatchedKeys()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var filter = new EmailAttemptFilter(database);
        var key = Guid.NewGuid();
        var user = Guid.NewGuid();
        var revision = new string('A', 64);

        ActionExecutingContext ReceiptRequest(Guid? bodyKey)
        {
            var context = Request(key, user, "test@example.com");
            context.HttpContext.Request.Path = "/api/pelican-data/conferences/example/receipt/send";
            context.ActionArguments["request"] = new PaperReceiptSendRequest(revision, bodyKey?.ToString("N"));
            return context;
        }

        var first = ReceiptRequest(null);
        await filter.OnActionExecutionAsync(first, () => Task.FromResult(
            new ActionExecutedContext(first, [], first.Controller) { Result = new NoContentResult() }));

        var retry = ReceiptRequest(key);
        retry.HttpContext.Request.Headers.Remove(EmailAttemptFilter.HeaderName);
        await filter.OnActionExecutionAsync(retry, UnexpectedSend);
        Assert.Equal(204, Assert.IsType<StatusCodeResult>(retry.Result).StatusCode);

        var mismatch = ReceiptRequest(Guid.NewGuid());
        await filter.OnActionExecutionAsync(mismatch, UnexpectedSend);
        Assert.IsType<BadRequestObjectResult>(mismatch.Result);

        var stale = ReceiptRequest(null);
        stale.HttpContext.Request.Headers.Remove(EmailAttemptFilter.HeaderName);
        await filter.OnActionExecutionAsync(stale, UnexpectedSend);
        Assert.IsType<BadRequestObjectResult>(stale.Result);
    }

    private static Task<ActionExecutedContext> UnexpectedSend() =>
        throw new InvalidOperationException("The same attempt must not send another email.");

    private static ActionExecutingContext Request(Guid id, Guid user, string recipient)
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim(ClaimTypes.Role, "Admin")], "Test"))
        };
        http.Request.Path = "/api/pelican-data/email-settings/test";
        http.Request.Headers[EmailAttemptFilter.HeaderName] = id.ToString();
        return new ActionExecutingContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), [],
            new Dictionary<string, object?>
            {
                ["request"] = new EmailTestRequest(recipient),
                ["cancellationToken"] = http.RequestAborted
            }, new object());
    }
}
