extern alias ConsumersApp;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using Xunit;

namespace Pelican.EventEditor.Tests;

public sealed class ConsumersAuthorizationTests
{
    [Theory]
    [InlineData("/api/info", null, 200)]
    [InlineData("/api/info/logs/2026-11-13", null, 401)]
    [InlineData("/api/consumers", "invalid", 401)]
    [InlineData("/api/consumers", "valid", 200)]
    public async Task Applies_users_token_validation(string path, string? token, int expectedStatus)
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = "GET";
        context.Request.Path = path;
        if (token is not null)
        {
            context.Request.Headers.Authorization = $"Bearer {token}";
        }

        var middleware = new ConsumersApp::Pelican.Consumers.JwtAuthorizationMiddleware(
            _ => Task.CompletedTask, new UsersClientFactory(),
            NullLogger<ConsumersApp::Pelican.Consumers.JwtAuthorizationMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(expectedStatus, context.Response.StatusCode);
    }

    private sealed class UsersClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new UsersHandler())
        {
            BaseAddress = new Uri("http://users.invalid")
        };
    }

    private sealed class UsersHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("/api/Login/me", request.RequestUri?.AbsolutePath);
            var status = request.Headers.Authorization?.Parameter == "valid" ? HttpStatusCode.OK : HttpStatusCode.Unauthorized;
            return Task.FromResult(new HttpResponseMessage(status));
        }
    }
}
