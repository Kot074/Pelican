using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Moq;
using Pelican.Users.Services.ProxyDataService;
using Xunit;

namespace Pelican.Users.Tests.Services;

public sealed class ProxyDataServiceTests
{
    [Fact]
    public async Task Crud_forwards_user_bearer_without_service_key()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = System.Net.Http.Json.JsonContent.Create(Array.Empty<ProxyUserDto>())
        });
        var service = CreateService(handler, "proxy-secret", "Bearer user-token");

        await service.GetUsersAsync();

        Assert.Equal("Bearer user-token", handler.LastRequest!.Headers.Authorization!.ToString());
        Assert.False(handler.LastRequest.Headers.Contains("X-Pelican-Service-Key"));
    }

    [Fact]
    public async Task Refresh_user_lookup_forwards_body_token_as_bearer()
    {
        var user = new ProxyUserDto(Guid.NewGuid(), "A", "B", "", "a@example.test", "123", null, "Admin", DateTime.UtcNow, null);
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = System.Net.Http.Json.JsonContent.Create(user)
        });
        var service = CreateService(handler, "proxy-secret", null);

        await service.GetUserAsync(user.Id, "Bearer refresh-flow-token");

        Assert.Equal("Bearer refresh-flow-token", handler.LastRequest!.Headers.Authorization!.ToString());
        Assert.False(handler.LastRequest.Headers.Contains("X-Pelican-Service-Key"));
    }

    [Fact]
    public async Task Internal_request_forwards_only_service_key()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = System.Net.Http.Json.JsonContent.Create(false)
        });
        var service = CreateService(handler, "proxy-secret", "Bearer user-token");

        Assert.False(await service.HasAdminAsync());

        Assert.Equal("proxy-secret", handler.LastRequest!.Headers.GetValues("X-Pelican-Service-Key").Single());
        Assert.Null(handler.LastRequest.Headers.Authorization);
        Assert.True(handler.LastRequest.Content is null or System.Net.Http.Json.JsonContent);
    }

    [Fact]
    public async Task Crud_without_bearer_fails_closed()
    {
        var service = CreateService(new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)), "proxy-secret", null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetUsersAsync());
    }

    [Fact]
    public async Task Internal_call_without_service_key_fails_closed()
    {
        var service = CreateService(new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)), null, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.HasAdminAsync());
    }

    [Fact]
    public async Task Delete_last_admin_maps_proxy_problem_to_legacy_domain_error()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = System.Net.Http.Json.JsonContent.Create(new { detail = "Нельзя удалить единственного администратора в системе" })
        });
        var service = CreateService(handler, "proxy-secret", "Bearer admin-token");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteUserAsync(Guid.NewGuid()));

        Assert.Contains("единственного администратора", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static Pelican.Users.Services.ProxyDataService.ProxyDataService CreateService(RecordingHandler handler, string? key, string? authorization)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(item => item.CreateClient("ProxyService")).Returns(new HttpClient(handler) { BaseAddress = new Uri("http://proxy.test") });
        var settings = new Dictionary<string, string?>();
        if (key is not null) settings["ServiceAuthentication:Key"] = key;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var accessor = new HttpContextAccessor();
        if (authorization is not null)
        {
            accessor.HttpContext = new DefaultHttpContext();
            accessor.HttpContext.Request.Headers.Authorization = authorization;
        }
        return new Pelican.Users.Services.ProxyDataService.ProxyDataService(factory.Object, configuration, accessor);
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = new HttpRequestMessage(request.Method, request.RequestUri);
            LastRequest.Headers.Authorization = request.Headers.Authorization;
            foreach (var header in request.Headers.Where(header => header.Key != "Authorization"))
                LastRequest.Headers.TryAddWithoutValidation(header.Key, header.Value);
            return Task.FromResult(responseFactory(request));
        }
    }
}