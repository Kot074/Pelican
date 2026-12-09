using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pelican.Events.Models;
using Xunit;

namespace Pelican.EventEditor.Tests;

public sealed class FileUploadContractTests : IClassFixture<FileUploadApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly FileUploadApplicationFactory _factory;

    public FileUploadContractTests(FileUploadApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "file-upload-test-token");
    }

    [Fact]
    public async Task EventUploadsWithMatchingNormalizedNamesKeepSeparateFiles()
    {
        using var firstContent = new StringContent("first event", Encoding.UTF8, "application/octet-stream");
        using var secondContent = new StringContent("second event", Encoding.UTF8, "application/octet-stream");

        using var firstResponse = await _client.PostAsync("/api/events-files/upload?fileName=Agenda%20Final.pdf", firstContent);
        using var secondResponse = await _client.PostAsync("/api/events-files/upload?fileName=agenda-final.pdf", secondContent);

        firstResponse.EnsureSuccessStatusCode();
        secondResponse.EnsureSuccessStatusCode();
        var firstFile = Assert.IsType<FileUploadResponse>(await firstResponse.Content.ReadFromJsonAsync<FileUploadResponse>());
        var secondFile = Assert.IsType<FileUploadResponse>(await secondResponse.Content.ReadFromJsonAsync<FileUploadResponse>());
        Assert.Equal("agenda-final.pdf", firstFile.FileName);
        Assert.Equal(firstFile.FileName, secondFile.FileName);
        Assert.NotEqual(firstFile.FilePath, secondFile.FilePath);
        Assert.Equal("first event", _factory.UploadedFiles[firstFile.FilePath]);
        Assert.Equal("second event", _factory.UploadedFiles[secondFile.FilePath]);
    }

    [Theory]
    [InlineData("/api/events-files/upload", "")]
    [InlineData("/api/events-files/upload?fileName=blank.pdf", "")]
    public async Task EventsUploadRejectsMissingNameOrEmptyBody(string path, string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/octet-stream");
        using var response = await _client.PostAsync(path, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task BannerUploadRejectsMissingMultipartFile()
    {
        using var content = new MultipartFormDataContent();
        using var response = await _client.PostAsync("/api/banner-files", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

public sealed class FileUploadApplicationFactory : WebApplicationFactory<Program>
{
    public Dictionary<string, string> UploadedFiles { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["UsersService:BaseUrl"] = "http://users.invalid",
                ["ProxyService:BaseUrl"] = "http://proxy.invalid",
                ["AppSettings:LogFilePath"] = Path.Combine(Path.GetTempPath(), "pelican-event-editor-file-tests")
            }));
        builder.ConfigureServices(services =>
        {
            services.AddAuthentication("Test")
                .AddScheme<AuthenticationSchemeOptions, FileUploadTestAuthenticationHandler>("Test", _ => { });
            services.AddHttpClient("UsersService").ConfigurePrimaryHttpMessageHandler(() => new ToolsTestUsersHandler());
            services.AddHttpClient("ProxyService").ConfigurePrimaryHttpMessageHandler(() => new FileUploadProxyHandler(UploadedFiles));
        });
    }

    private sealed class FileUploadProxyHandler(Dictionary<string, string> files) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/files", request.RequestUri!.AbsolutePath);
            var path = QueryHelpers.ParseQuery(request.RequestUri.Query)["path"].ToString();
            files[path] = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}

public sealed class FileUploadTestAuthenticationHandler(
    Microsoft.Extensions.Options.IOptionsMonitor<AuthenticationSchemeOptions> options,
    Microsoft.Extensions.Logging.ILoggerFactory logger,
    System.Text.Encodings.Web.UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "contract-test")], Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
