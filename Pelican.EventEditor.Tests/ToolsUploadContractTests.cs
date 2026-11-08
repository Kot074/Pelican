using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Pelican.EventEditor.Tests;

public sealed class ToolsUploadContractTests : IClassFixture<ToolsUploadApplicationFactory>
{
    private readonly HttpClient _client;

    public ToolsUploadContractTests(ToolsUploadApplicationFactory factory)
    {
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "contract-test-token");
    }

    [Fact]
    public async Task RibUploadRequiresNonEmptyPdf()
    {
        using var noFile = new MultipartFormDataContent();
        using var missingFileResponse = await _client.PostAsync("/api/Rib/rib", noFile);
        Assert.Equal(HttpStatusCode.BadRequest, missingFileResponse.StatusCode);

        using var invalidFile = new MultipartFormDataContent
        {
            { new ByteArrayContent([1, 2, 3]), "file", "report.txt" }
        };
        using var invalidFileResponse = await _client.PostAsync("/api/Rib/rib", invalidFile);
        Assert.Equal(HttpStatusCode.BadRequest, invalidFileResponse.StatusCode);
    }

    [Fact]
    public async Task RisUploadRequiresYearAndNonEmptyPdf()
    {
        using var noYear = new MultipartFormDataContent
        {
            { new ByteArrayContent([1, 2, 3]), "file", "report.pdf" }
        };
        using var missingYearResponse = await _client.PostAsync("/api/Ris/protocol-file", noYear);
        Assert.Equal(HttpStatusCode.BadRequest, missingYearResponse.StatusCode);

        using var emptyFile = new MultipartFormDataContent
        {
            { new StringContent("2026"), "year" },
            { new ByteArrayContent([]), "file", "report.pdf" }
        };
        using var emptyFileResponse = await _client.PostAsync("/api/Ris/protocol-file", emptyFile);
        Assert.Equal(HttpStatusCode.BadRequest, emptyFileResponse.StatusCode);
    }

    [Fact]
    public async Task OrganizingCommitteeUploadRequiresNonEmptyFile()
    {
        using var form = new MultipartFormDataContent();
        using var response = await _client.PostAsync("/api/OrganizingCommittee/document-file", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OrganizingCommitteePreservesProxyErrorStatusAndBody()
    {
        using var response = await _client.GetAsync("/api/OrganizingCommittee/documents");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("Ошибка при обращении к прокси-сервису", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BannersPreserveProxyErrorStatusAndReturnStructuredError()
    {
        using var response = await _client.GetAsync("/api/banners?side=74");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal((int)HttpStatusCode.BadGateway, body.RootElement.GetProperty("status").GetInt32());
        Assert.Contains("502", body.RootElement.GetProperty("error").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task BannersNeverExposeDownstreamErrorBody()
    {
        using var response = await _client.GetAsync("/api/banners?side=74");
        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("proxy-test-error", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ArchiveFailureNeverExposesDownstreamErrorBody()
    {
        using var response = await _client.GetAsync("/api/archive/categories");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("proxy-test-error", body, StringComparison.Ordinal);
    }

}

public sealed class ToolsUploadApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["UsersService:BaseUrl"] = "http://users.invalid",
                ["ProxyService:BaseUrl"] = "http://proxy.invalid",
                ["AppSettings:LogFilePath"] = Path.Combine(Path.GetTempPath(), "pelican-event-editor-upload-tests")
            }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IHttpClientFactory>();
            services.AddHttpClient("UsersService").ConfigurePrimaryHttpMessageHandler(() => new ToolsTestUsersHandler());
            services.AddHttpClient("ProxyService").ConfigurePrimaryHttpMessageHandler(() => new RejectingProxyHandler());
        });
    }
}

internal sealed class ToolsTestUsersHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        });
}

internal sealed class RejectingProxyHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway)
        {
            Content = new StringContent("proxy-test-error", Encoding.UTF8, "text/plain")
        });
}
