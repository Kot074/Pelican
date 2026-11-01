using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Pelican.EventEditor.Tests;

public sealed class InfoAuthorizationTests : IClassFixture<EventEditorApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly EventEditorApplicationFactory _factory;

    public InfoAuthorizationTests(EventEditorApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ExactInfoGetIsAnonymous()
    {
        using var response = await _client.GetAsync("/api/info");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Pelican.EventEditor", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InfoResponseUsesUnifiedServiceContract()
    {
        using var response = await _client.GetAsync("/api/info");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Pelican.EventEditor", body.RootElement.GetProperty("name").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("version").GetString()));
        Assert.Equal("Unified event, banner, archive, and editor tools service", body.RootElement.GetProperty("description").GetString());
        Assert.True(body.RootElement.GetProperty("timestamp").TryGetDateTime(out var timestamp));
        Assert.Equal(DateTimeKind.Utc, timestamp.Kind);
        Assert.Equal(4, body.RootElement.EnumerateObject().Count());
    }

    [Theory]
    [InlineData("GET", "/api/info/")]
    [InlineData("POST", "/api/info")]
    [InlineData("OPTIONS", "/api/info")]
    [InlineData("GET", "/api/info/logs/2026-10-29")]
    [InlineData("GET", "/api/events")]
    [InlineData("GET", "/api/archive/categories")]
    [InlineData("GET", "/api/Rib/rib_old")]
    public async Task AllOtherRoutesRequireBearerToken(string method, string path)
    {
        using var response = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/events")]
    [InlineData("GET", "/api/sections")]
    [InlineData("GET", "/api/categories")]
    [InlineData("GET", "/api/file-names")]
    [InlineData("GET", "/api/banners")]
    [InlineData("GET", "/api/archive/categories")]
    [InlineData("GET", "/api/Rib/rib_old")]
    [InlineData("GET", "/api/Ris/years")]
    [InlineData("GET", "/api/ScientificCouncil/years")]
    [InlineData("GET", "/api/OrganizingCommittee/documents")]
    [InlineData("POST", "/api/events-files/upload?fileName=contract-test.pdf")]
    public void MigratedModuleRoutesAreMapped(string method, string path)
    {
        var expectedRoute = path.Split('?', 2)[0].TrimStart('/');
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;
        var matchingEndpoints = endpoints.OfType<RouteEndpoint>().Where(endpoint =>
            endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains(method, StringComparer.OrdinalIgnoreCase) == true &&
            string.Equals(endpoint.RoutePattern.RawText, expectedRoute, StringComparison.OrdinalIgnoreCase));

        Assert.Single(matchingEndpoints);
    }

    [Fact]
    public async Task UnifiedDailyLogUsesConfiguredPathAndDownloadContract()
    {
        var date = new DateTime(2026, 10, 30);
        var logDirectory = Path.Combine(Path.GetTempPath(), "pelican-event-editor-tests");
        var logPath = Path.Combine(logDirectory, $"log-{date:yyyyMMdd}.txt");
        const string expectedContent = "EventEditor contract-test log";
        Directory.CreateDirectory(logDirectory);
        await File.WriteAllTextAsync(logPath, expectedContent);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/info/logs/{date:yyyy-MM-dd}");
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "valid-test-token");
            using var response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal($"log-{date:yyyyMMdd}.txt", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
            Assert.Equal(expectedContent, await response.Content.ReadAsStringAsync());
        }
        finally
        {
            File.Delete(logPath);
        }
    }

    [Fact]
    public void ExactlyOneInfoAndDailyLogEndpointAreMapped()
    {
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .ToArray();

        Assert.Single(endpoints.Where(endpoint =>
            endpoint.RoutePattern.RawText == "api/info" &&
            endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("GET") == true));
        Assert.Single(endpoints.Where(endpoint =>
            endpoint.RoutePattern.RawText?.StartsWith("api/info/logs/", StringComparison.Ordinal) == true &&
            endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("GET") == true));
    }
}

public sealed class EventEditorApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["UsersService:BaseUrl"] = "http://users.invalid",
                ["AppSettings:LogFilePath"] = Path.Combine(Path.GetTempPath(), "pelican-event-editor-tests")
            }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IServer>();
            services.AddHttpClient("UsersService").ConfigurePrimaryHttpMessageHandler(() => new SuccessfulUsersHandler());
        });
    }
}

internal sealed class SuccessfulUsersHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        });
}