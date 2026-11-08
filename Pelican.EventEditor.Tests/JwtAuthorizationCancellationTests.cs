using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;
using Pelican.EventEditor.Common;
using Xunit;

namespace Pelican.EventEditor.Tests;

public sealed class JwtAuthorizationCancellationTests
{
    [Fact]
    public async Task ClientCancellationIsPropagatedWithoutWritingTimeoutResponse()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var context = CreateContext(cancellation.Token);
        var middleware = CreateMiddleware(new RequestAbortedHandler());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => middleware.InvokeAsync(context));

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task DownstreamTimeoutReturnsServiceUnavailable()
    {
        var context = CreateContext(CancellationToken.None);
        var middleware = CreateMiddleware(new TimeoutHandler());

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
    }

    private static DefaultHttpContext CreateContext(CancellationToken cancellationToken)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = "/api/events";
        context.Request.Headers.Authorization = "Bearer unit-test-token";
        context.Features.Set<IHttpRequestLifetimeFeature>(new RequestLifetimeFeature(cancellationToken));
        return context;
    }

    private static JwtAuthorizationMiddleware CreateMiddleware(HttpMessageHandler handler)
    {
        var factory = new UnitTestHttpClientFactory(handler);
        return new JwtAuthorizationMiddleware(
            _ => Task.CompletedTask,
            factory,
            NullLogger<JwtAuthorizationMiddleware>.Instance);
    }

    private sealed class UnitTestHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false)
        {
            BaseAddress = new Uri("http://users.invalid")
        };
    }

    private sealed class RequestAbortedHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromCanceled<HttpResponseMessage>(cancellationToken);
    }

    private sealed class TimeoutHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(new TaskCanceledException("test timeout", new TimeoutException()));
    }

    private sealed class RequestLifetimeFeature(CancellationToken requestAborted) : IHttpRequestLifetimeFeature
    {
        public CancellationToken RequestAborted { get; set; } = requestAborted;

        public void Abort()
        {
        }
    }
}