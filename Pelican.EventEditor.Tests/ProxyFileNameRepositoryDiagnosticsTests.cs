using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Pelican.Events.Services.FileNameService;
using Xunit;

namespace Pelican.EventEditor.Tests;

public sealed class ProxyFileNameRepositoryDiagnosticsTests
{
    [Fact]
    public async Task DownstreamFailureLogsSafeStatusWithoutBodyOrAuthorization()
    {
        const string downstreamSecret = "downstream-secret-body";
        const string bearerSecret = "bearer-secret-value";
        var handler = new StaticResponseHandler(() => new HttpResponseMessage(HttpStatusCode.BadGateway)
        {
            Content = new StringContent(downstreamSecret)
        });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://proxy.invalid") };
        var logs = new CapturingLogger<ProxyFileNameRepository>();
        var httpContextAccessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext()
        };
        httpContextAccessor.HttpContext.Request.Headers.Authorization = $"Bearer {bearerSecret}";
        var repository = new ProxyFileNameRepository(
            new SingleClientFactory(client),
            httpContextAccessor,
            logs);

        await Assert.ThrowsAsync<HttpRequestException>(() => repository.GetAllAsync(CancellationToken.None));

        var renderedLog = string.Join(" ", logs.Messages);
        Assert.Contains("list file names", renderedLog, StringComparison.Ordinal);
        Assert.Contains("502", renderedLog, StringComparison.Ordinal);
        Assert.DoesNotContain(downstreamSecret, renderedLog, StringComparison.Ordinal);
        Assert.DoesNotContain(bearerSecret, renderedLog, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RequestCancellationIsNotLoggedAsDependencyTimeout()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var handler = new CancelingHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://proxy.invalid") };
        var logs = new CapturingLogger<ProxyFileNameRepository>();
        var repository = new ProxyFileNameRepository(new SingleClientFactory(client), new HttpContextAccessor(), logs);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => repository.GetAllAsync(cancellation.Token));

        Assert.Empty(logs.Messages);
    }

    private sealed class SingleClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class StaticResponseHandler(Func<HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responseFactory());
    }

    private sealed class CancelingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                throw new InvalidOperationException("Expected request cancellation token to be canceled.");
            }

            return Task.FromCanceled<HttpResponseMessage>(cancellationToken);
        }
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }
}