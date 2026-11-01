using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Pelican.EventEditor.Tests;

public sealed class EventsReadContractTests : IClassFixture<EventsReadApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly EventsProxyHandler _proxyHandler;

    public EventsReadContractTests(EventsReadApplicationFactory factory)
    {
        _client = factory.CreateClient();
        _proxyHandler = factory.ProxyHandler;
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "events-contract-token");
    }

    [Fact]
    public async Task GetEventsPreservesPayloadEnrichesTitlesAndForwardsBearerToken()
    {
        ClearObservedRequests();
        using var response = await _client.GetAsync("/api/events");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var eventItem = Assert.Single(body.RootElement.EnumerateArray());
        Assert.Equal(12, eventItem.GetProperty("sectionId").GetInt32());
        Assert.Equal(34, eventItem.GetProperty("categoryId").GetInt32());
        Assert.Equal("Events", eventItem.GetProperty("sectionTitle").GetString());
        Assert.Equal("Conferences", eventItem.GetProperty("categoryTitle").GetString());
        var contentItem = Assert.Single(eventItem.GetProperty("contentItems").EnumerateArray());
        Assert.Equal(56, contentItem.GetProperty("id").GetInt32());
        Assert.Equal("Annual meeting", contentItem.GetProperty("title").GetString());
        Assert.Equal("https://example.invalid/event", contentItem.GetProperty("fileUrl").GetString());

        var getRequests = _proxyHandler.Requests.Where(request => request.Method == HttpMethod.Get).ToArray();
        Assert.Equal(3, getRequests.Length);
        Assert.All(_proxyHandler.Requests, request =>
        {
            Assert.Equal("events-contract-token", request.AuthorizationParameter);
        });
        Assert.Contains(getRequests, request => request.Path == "/api/events");
        Assert.Contains(getRequests, request => request.Path == "/api/sections");
        Assert.Contains(getRequests, request => request.Path == "/api/categories");
    }

    [Fact]
    public async Task CreateSectionPreservesProxyCreatedStatusAndRequestContract()
    {
        ClearObservedRequests();
        using var response = await _client.PostAsync(
            "/api/sections",
            new StringContent("{\"title\":\"New section\",\"description\":\"Section description\"}", Encoding.UTF8, "application/json"));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(91, body.RootElement.GetProperty("id").GetInt32());
        Assert.Equal("New section", body.RootElement.GetProperty("title").GetString());

        var request = Assert.Single(_proxyHandler.Requests.Where(item => item.Method == HttpMethod.Post && item.Path == "/api/sections"));
        Assert.Equal("events-contract-token", request.AuthorizationParameter);
        using var requestBody = JsonDocument.Parse(request.Body!);
        Assert.Equal("New section", requestBody.RootElement.GetProperty("title").GetString());
        Assert.Equal("Section description", requestBody.RootElement.GetProperty("description").GetString());
    }

    [Fact]
    public async Task CreateCategoryMapsSectionIdToProxyContractAndPreservesCreatedStatus()
    {
        ClearObservedRequests();
        using var response = await _client.PostAsync(
            "/api/categories",
            new StringContent("{\"title\":\"New category\",\"sectionId\":21}", Encoding.UTF8, "application/json"));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(92, body.RootElement.GetProperty("id").GetInt32());
        Assert.Equal("New category", body.RootElement.GetProperty("title").GetString());

        var request = Assert.Single(_proxyHandler.Requests.Where(item => item.Method == HttpMethod.Post && item.Path == "/api/categories"));
        Assert.Equal("events-contract-token", request.AuthorizationParameter);
        using var requestBody = JsonDocument.Parse(request.Body!);
        Assert.Equal("New category", requestBody.RootElement.GetProperty("title").GetString());
        Assert.Equal("21", requestBody.RootElement.GetProperty("section").GetString());
        Assert.False(requestBody.RootElement.TryGetProperty("sectionId", out _));
    }

    private void ClearObservedRequests()
    {
        while (_proxyHandler.Requests.TryDequeue(out _))
        {
        }
    }
}

public sealed class EventsReadApplicationFactory : WebApplicationFactory<Program>
{
    public EventsProxyHandler ProxyHandler { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["UsersService:BaseUrl"] = "http://users.invalid",
                ["ProxyService:BaseUrl"] = "http://proxy.invalid",
                ["AppSettings:LogFilePath"] = Path.Combine(Path.GetTempPath(), "pelican-event-editor-events-tests")
            }));
        builder.ConfigureServices(services =>
        {
            services.AddHttpClient("UsersService").ConfigurePrimaryHttpMessageHandler(() => new EventsUsersHandler());
            services.AddHttpClient("ProxyService").ConfigurePrimaryHttpMessageHandler(() => ProxyHandler);
        });
    }
}

public sealed class EventsUsersHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        });
}

public sealed class EventsProxyHandler : HttpMessageHandler
{
    public ConcurrentQueue<ObservedProxyRequest> Requests { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.PathAndQuery;
        var requestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Enqueue(new ObservedProxyRequest(request.Method, path, request.Headers.Authorization?.Parameter, requestBody));

        if (request.Method == HttpMethod.Post && path == "/api/sections")
        {
            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("{\"id\":91,\"title\":\"New section\",\"description\":\"Section description\"}", Encoding.UTF8, "application/json")
            };
        }

        if (request.Method == HttpMethod.Post && path == "/api/categories")
        {
            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("{\"id\":92,\"title\":\"New category\",\"sectionId\":21}", Encoding.UTF8, "application/json")
            };
        }

        var payload = path switch
        {
            "/api/events" => "[{\"sectionId\":12,\"categoryId\":34,\"contentItems\":[{\"id\":56,\"title\":\"Annual meeting\",\"fileUrl\":\"https://example.invalid/event\"}]}]",
            "/api/sections" => "[{\"id\":12,\"title\":\"Events\"}]",
            "/api/categories" => "[{\"id\":34,\"title\":\"Conferences\"}]",
            _ => throw new InvalidOperationException($"Unexpected Proxy path: {path}")
        };

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
    }
}

public sealed record ObservedProxyRequest(HttpMethod Method, string Path, string? AuthorizationParameter, string? Body);