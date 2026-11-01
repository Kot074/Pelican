using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Pelican.EventEditor.Tests;

public sealed class FileUploadContractTests : IClassFixture<FileUploadApplicationFactory>
{
    private readonly HttpClient _client;

    public FileUploadContractTests(FileUploadApplicationFactory factory)
    {
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "file-upload-test-token");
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
        });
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