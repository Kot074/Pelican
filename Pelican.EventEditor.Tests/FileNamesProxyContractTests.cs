using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Pelican.EventEditor.Tests;

public sealed class FileNamesProxyContractTests : IClassFixture<FileNamesApplicationFactory>
{
    private readonly HttpClient client;
    private readonly FileNamesProxyHandler proxyHandler;

    public FileNamesProxyContractTests(FileNamesApplicationFactory factory)
    {
        client = factory.CreateClient();
        proxyHandler = factory.ProxyHandler;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "file-names-contract-token");
    }

    [Fact]
    public async Task FileNameRoutesForwardBearerAndPreserveProxyContracts()
    {
        using var listResponse = await client.GetAsync("/api/file-names");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        using var list = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        Assert.Equal("banner.jpg", list.RootElement[0].GetProperty("name").GetString());

        using var createResponse = await client.PostAsync("/api/file-names",
            new StringContent("{\"name\":\"poster.pdf\"}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        using var updateResponse = await client.PutAsync("/api/file-names/7",
            new StringContent("{\"name\":\"updated.pdf\"}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        using var deleteResponse = await client.DeleteAsync("/api/file-names/7");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        Assert.Collection(proxyHandler.Requests,
            request => AssertRequest(request, HttpMethod.Get, "/api/pelican-data/file-names", null),
            request => AssertRequest(request, HttpMethod.Post, "/api/pelican-data/file-names", "poster.pdf"),
            request => AssertRequest(request, HttpMethod.Put, "/api/pelican-data/file-names/7", "updated.pdf"),
            request => AssertRequest(request, HttpMethod.Delete, "/api/pelican-data/file-names/7", null));
    }

    [Fact]
    public async Task MissingFileNameMapsToNotFound()
    {
        using var response = await client.GetAsync("/api/file-names/999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(proxyHandler.Requests, request => request.Path == "/api/pelican-data/file-names/999");
    }

    private static void AssertRequest(ObservedFileNameRequest request, HttpMethod method, string path, string? expectedName)
    {
        Assert.Equal(method, request.Method);
        Assert.Equal(path, request.Path);
        Assert.Equal("file-names-contract-token", request.Authorization);
        Assert.Equal(expectedName, request.Name);
    }
}

public sealed class FileNamesApplicationFactory : WebApplicationFactory<Program>
{
    public FileNamesProxyHandler ProxyHandler { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["UsersService:BaseUrl"] = "http://users.invalid",
                ["ProxyService:BaseUrl"] = "http://proxy.invalid",
                ["AppSettings:LogFilePath"] = Path.Combine(Path.GetTempPath(), "pelican-event-editor-file-names-tests")
            }));
        builder.ConfigureServices(services =>
        {
            services.AddHttpClient("ProxyService").ConfigurePrimaryHttpMessageHandler(() => ProxyHandler);
            services.AddHttpClient("UsersService").ConfigurePrimaryHttpMessageHandler(() => new FileNamesUsersHandler());
        });
    }
}

public sealed class FileNamesUsersHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        });
}

public sealed class FileNamesProxyHandler : HttpMessageHandler
{
    public ConcurrentQueue<ObservedFileNameRequest> Requests { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.PathAndQuery;
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        string? name = null;
        if (!string.IsNullOrEmpty(body))
        {
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.TryGetProperty("name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String)
                name = nameElement.GetString();
        }
        Requests.Enqueue(new ObservedFileNameRequest(request.Method, path, request.Headers.Authorization?.Parameter, name));

        if (path.EndsWith("/999", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        if (request.Method == HttpMethod.Delete)
            return new HttpResponseMessage(HttpStatusCode.NoContent);

        var result = request.Method == HttpMethod.Get && path == "/api/pelican-data/file-names"
            ? JsonSerializer.Serialize(new[] { new { id = 1, name = "banner.jpg", createdAt = DateTime.UtcNow, updatedAt = (DateTime?)null } })
            : JsonSerializer.Serialize(new { id = 7, name = name ?? "existing.jpg", createdAt = DateTime.UtcNow, updatedAt = (DateTime?)null });
        return new HttpResponseMessage(request.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK)
        {
            Content = new StringContent(result, Encoding.UTF8, "application/json")
        };
    }
}

public sealed record ObservedFileNameRequest(HttpMethod Method, string Path, string? Authorization, string? Name);