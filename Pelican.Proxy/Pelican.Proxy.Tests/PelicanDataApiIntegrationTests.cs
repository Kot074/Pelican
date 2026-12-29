using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Pelican.Proxy.Common;
using Pelican.Proxy.Data;
using Pelican.Proxy.DTOs;
using Pelican.Proxy.Models;
using Pelican.Proxy.Services.BannersService;
using Pelican.Proxy.PelicanData;
using Pelican.Proxy.Services.LogService;
using Serilog;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class PelicanDataApiIntegrationTests
{
    private const string JwtSecret = "test-only-jwt-signing-secret-with-enough-bytes-123456";
    private const string ServiceKey = "test-only-internal-service-key";
    private const string TestPhone = "1234567890";

    [Theory]
    [InlineData("Admin", HttpStatusCode.OK)]
    [InlineData("User", HttpStatusCode.Forbidden)]
    public async Task Users_routes_use_current_database_role(string role, HttpStatusCode expected)
    {
        await using var host = await CreateHostAsync();
        var user = await AddUserAsync(host, role);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/pelican-data/users");
        request.Headers.Authorization = Bearer(CreateToken(user.Id, role));

        using var response = await host.Client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.OK)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Jwt_validates_signature_and_expiration_and_sets_current_principal()
    {
        await using var host = await CreateHostAsync();
        var user = await AddUserAsync(host, "Admin");

        using var expired = new HttpRequestMessage(HttpMethod.Get, "/test/principal");
        expired.Headers.Authorization = Bearer(CreateToken(user.Id, "Admin", DateTime.UtcNow.AddMinutes(-2)));
        using var expiredResponse = await host.Client.SendAsync(expired);
        Assert.Equal(HttpStatusCode.Unauthorized, expiredResponse.StatusCode);

        using var badSignature = new HttpRequestMessage(HttpMethod.Get, "/test/principal");
        badSignature.Headers.Authorization = Bearer(CreateToken(user.Id, "Admin", DateTime.UtcNow.AddMinutes(2), "another-test-signing-secret-123456789"));
        using var badResponse = await host.Client.SendAsync(badSignature);
        Assert.Equal(HttpStatusCode.Unauthorized, badResponse.StatusCode);

        using var valid = new HttpRequestMessage(HttpMethod.Get, "/test/principal");
        valid.Headers.Authorization = Bearer(CreateToken(user.Id, "User"));
        using var validResponse = await host.Client.SendAsync(valid);
        Assert.Equal(HttpStatusCode.OK, validResponse.StatusCode);
        Assert.Equal($"{user.Id}|Admin", await validResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Host_builds_with_scoped_storage_and_authorized_request_uses_it()
    {
        await using var host = await CreateHostAsync();
        var user = await AddUserAsync(host, "Admin");
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/pelican-data/users/{user.Id}");
        request.Headers.Authorization = Bearer(CreateToken(user.Id, "Admin"));

        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<PelicanUserDto>();
        Assert.NotNull(result);
        Assert.Equal(user.Id, result.Id);
    }

    [Fact]
    public void MySql_conference_event_date_maps_to_the_drivers_date_type()
    {
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>()
            .UseMySQL("Server=localhost;Database=mapping_test;User=mapping_test;Password=unused").Options;
        using var database = new PelicanDataDbContext(options);
        var property = database.Model.FindEntityType(typeof(ConferenceEntity))!.FindProperty(nameof(ConferenceEntity.EventDate))!;
        var mapping = property.GetRelationalTypeMapping();
        var converter = Assert.IsAssignableFrom<Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter>(mapping.Converter);
        var date = new DateOnly(2027, 5, 1);
        var providerDate = new DateTime(2027, 5, 1);

        Assert.Equal("date", mapping.StoreType);
        Assert.Equal(providerDate, converter.ConvertToProvider(date));
        Assert.Equal(date, converter.ConvertFromProvider(providerDate));
    }

    [Fact]
    public async Task Electronic_editions_have_a_separate_registry_and_lifecycle()
    {
        await using var host = await CreateHostAsync();
        var admin = await AddUserAsync(host, "Admin");
        host.Client.DefaultRequestHeaders.Authorization = Bearer(CreateToken(admin.Id, "Admin"));
        const string endpoint = "/api/pelican-data/conferences";
        const string editionQuery = "kind=electronic-edition";

        using var conferenceResponse = await host.Client.PostAsJsonAsync(endpoint, new ConferenceCreate("Конференция", null));
        Assert.Equal(HttpStatusCode.Created, conferenceResponse.StatusCode);
        Assert.Empty((await host.Client.GetFromJsonAsync<ConferenceEntity[]>($"{endpoint}?{editionQuery}"))!);

        using var editionResponse = await host.Client.PostAsJsonAsync($"{endpoint}?{editionQuery}", new ConferenceCreate("Издание", null));
        Assert.Equal(HttpStatusCode.Created, editionResponse.StatusCode);
        var edition = await editionResponse.Content.ReadFromJsonAsync<ConferenceEntity>();
        Assert.NotNull(edition);
        var path = $"{endpoint}/{edition.Id}";

        Assert.Equal("Конференция", Assert.Single((await host.Client.GetFromJsonAsync<ConferenceEntity[]>(endpoint))!).Name);
        Assert.Equal(edition.Id, Assert.Single((await host.Client.GetFromJsonAsync<ConferenceEntity[]>($"{endpoint}?{editionQuery}"))!).Id);
        using var wrongRegistry = await host.Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, wrongRegistry.StatusCode);
        Assert.Equal(edition.Id, (await host.Client.GetFromJsonAsync<ConferenceEntity>($"{path}?{editionQuery}"))?.Id);

        using var archive = await host.Client.PutAsJsonAsync($"{path}/status?{editionQuery}", new { archived = true });
        Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);
        Assert.Empty((await host.Client.GetFromJsonAsync<ConferenceEntity[]>($"{endpoint}?{editionQuery}"))!);
        Assert.Equal(edition.Id, Assert.Single((await host.Client.GetFromJsonAsync<ConferenceEntity[]>($"{endpoint}?archived=true&{editionQuery}"))!).Id);
    }

    [Fact]
    public async Task Conference_api_updates_and_clears_the_event_date()
    {
        await using var host = await CreateHostAsync();
        var admin = await AddUserAsync(host, "Admin");
        host.Client.DefaultRequestHeaders.Authorization = Bearer(CreateToken(admin.Id, "Admin"));
        const string endpoint = "/api/pelican-data/conferences";
        using var created = await host.Client.PostAsJsonAsync(endpoint, new ConferenceCreate("Конференция", null));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var conference = await created.Content.ReadFromJsonAsync<ConferenceEntity>();
        Assert.NotNull(conference);
        var path = $"{endpoint}/{conference.Id}";
        var eventDate = new DateOnly(2027, 5, 2);

        using var updated = await host.Client.PutAsJsonAsync(path, new { name = "Новое название", eventDate });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        var edited = await host.Client.GetFromJsonAsync<ConferenceEntity>(path);
        Assert.NotNull(edited);
        Assert.Equal("Новое название", edited.Name);
        Assert.Equal(eventDate, edited.EventDate);

        using var rename = await host.Client.PutAsJsonAsync(path, new { name = "Только название" });
        Assert.Equal(HttpStatusCode.NoContent, rename.StatusCode);
        Assert.Equal(eventDate, (await host.Client.GetFromJsonAsync<ConferenceEntity>(path))?.EventDate);

        using var cleared = await host.Client.PutAsJsonAsync(path, new { name = "Только название", eventDate = (DateOnly?)null });
        Assert.Equal(HttpStatusCode.NoContent, cleared.StatusCode);
        var withoutDate = await host.Client.GetFromJsonAsync<ConferenceEntity>(path);
        Assert.NotNull(withoutDate);
        Assert.Null(withoutDate.EventDate);
    }

    [Fact]
    public async Task Conference_api_round_trips_event_date_and_reuses_the_banner_link()
    {
        await using var host = await CreateHostAsync();
        var admin = await AddUserAsync(host, "Admin");
        var eventDate = new DateOnly(2027, 5, 1);
        var connection = host.Server.Services.GetRequiredService<SqliteConnection>();
        var options = new DbContextOptionsBuilder<ProxyDbContext>().UseSqlite(connection).Options;
        await using var proxyDatabase = new ProxyDbContext(options);
        await proxyDatabase.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        proxyDatabase.Add(new JosModule { Id = 74 });
        await proxyDatabase.SaveChangesAsync();
        var banners = new BannersService(proxyDatabase, host.Server.Services.GetRequiredService<Serilog.ILogger>());
        var source = await banners.CreateBannerAsync(new BannerCreateDto(
            74, "", "blue", "Конференция", "Афиша", new DateTime(2027, 5, 1), new DateTime(2027, 5, 3)));
        var bannerId = source.Id;
        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/conferences")
        {
            Content = JsonContent.Create(new ConferenceCreate("Конференция", eventDate, bannerId))
        };
        create.Headers.Authorization = Bearer(CreateToken(admin.Id, "Admin"));

        using var created = await host.Client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var conference = await created.Content.ReadFromJsonAsync<ConferenceEntity>();
        Assert.NotNull(conference);
        Assert.Equal(eventDate, conference.EventDate);

        using var get = new HttpRequestMessage(HttpMethod.Get, $"/api/pelican-data/conferences/{conference.Id}");
        get.Headers.Authorization = create.Headers.Authorization;
        using var fetched = await host.Client.SendAsync(get);
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        var savedConference = await fetched.Content.ReadFromJsonAsync<ConferenceEntity>();
        Assert.NotNull(savedConference);
        Assert.Equal(eventDate, savedConference.EventDate);
        Assert.Equal(bannerId, savedConference.BannerId);

        var bannerEdited = await banners.UpdateBannerAsync(bannerId,
            new BannerUpdateDto(StartDate: new DateTime(2027, 5, 2)));
        Assert.NotNull(bannerEdited);
        var module = await proxyDatabase.JosModules.SingleAsync(item => item.Id == 74);
        module.Content = "<!-- Joomla module heading -->" + module.Content;
        await proxyDatabase.SaveChangesAsync();

        using var reread = await host.Client.SendAsync(new HttpRequestMessage(HttpMethod.Get, get.RequestUri)
        {
            Headers = { Authorization = create.Headers.Authorization }
        });
        Assert.Equal(HttpStatusCode.OK, reread.StatusCode);
        Assert.Equal(new DateOnly(2027, 5, 2), (await reread.Content.ReadFromJsonAsync<ConferenceEntity>())?.EventDate);

        var newDate = new DateOnly(2027, 6, 10);
        using var edit = new HttpRequestMessage(HttpMethod.Put, get.RequestUri)
        {
            Headers = { Authorization = create.Headers.Authorization },
            Content = JsonContent.Create(new { name = conference.Name, eventDate = newDate })
        };
        using var edited = await host.Client.SendAsync(edit);
        Assert.Equal(HttpStatusCode.NoContent, edited.StatusCode);
        proxyDatabase.ChangeTracker.Clear();
        var moved = await banners.GetBannerByIdAsync(bannerId);
        Assert.NotNull(moved);
        Assert.Equal(new DateTime(2027, 6, 10), moved.StartDate);
        Assert.Equal(new DateTime(2027, 6, 11), moved.EndDate);
        Assert.Equal(source.Title, moved.Title);
        Assert.StartsWith("<!-- Joomla module heading -->", (await proxyDatabase.JosModules.SingleAsync()).Content);

        using var archive = new HttpRequestMessage(HttpMethod.Put, $"/api/pelican-data/conferences/{conference.Id}/status")
        {
            Content = JsonContent.Create(new ConferenceStatus(true))
        };
        archive.Headers.Authorization = create.Headers.Authorization;
        using var archived = await host.Client.SendAsync(archive);
        Assert.Equal(HttpStatusCode.NoContent, archived.StatusCode);

        using var retry = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/conferences")
        {
            Content = JsonContent.Create(new ConferenceCreate("Повтор", eventDate, bannerId))
        };
        retry.Headers.Authorization = create.Headers.Authorization;
        using var reused = await host.Client.SendAsync(retry);
        Assert.Equal(HttpStatusCode.OK, reused.StatusCode);
        var existingConference = await reused.Content.ReadFromJsonAsync<ConferenceEntity>();
        Assert.NotNull(existingConference);
        Assert.Equal(conference.Id, existingConference.Id);
        Assert.True(existingConference.Archived);
        Assert.Equal(newDate, existingConference.EventDate);

        using var lookup = new HttpRequestMessage(HttpMethod.Get, $"/api/pelican-data/conferences/by-banner/{bannerId}");
        lookup.Headers.Authorization = create.Headers.Authorization;
        using var found = await host.Client.SendAsync(lookup);
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var link = await found.Content.ReadFromJsonAsync<Dictionary<string, Guid?>>();
        Assert.NotNull(link);
        Assert.Equal(conference.Id, link["id"]);
    }

    [Fact]
    public async Task User_api_round_trips_cyrillic_names_without_changes()
    {
        await using var host = await CreateHostAsync();
        var admin = await AddUserAsync(host, "Admin");
        var userId = Guid.NewGuid();
        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/users")
        {
            Content = JsonContent.Create(new CreatePelicanUserRequest(userId, "Алексей", "Козлов", "Алексеевич",
                "cyrillic-api@example.test", "1234509876", null, "test-hash", "User", DateTime.UtcNow))
        };
        create.Headers.Authorization = Bearer(CreateToken(admin.Id, "Admin"));
        using var createResponse = await host.Client.SendAsync(create);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<PelicanUserDto>();
        Assert.NotNull(created);
        Assert.Equal("Алексей", created.Name);
        Assert.Equal("Козлов", created.LastName);
        Assert.Equal("Алексеевич", created.Patronymic);

        using var read = new HttpRequestMessage(HttpMethod.Get, $"/api/pelican-data/users/{created.Id}");
        read.Headers.Authorization = Bearer(CreateToken(admin.Id, "Admin"));
        using var readResponse = await host.Client.SendAsync(read);

        Assert.Equal(HttpStatusCode.OK, readResponse.StatusCode);
        var result = await readResponse.Content.ReadFromJsonAsync<PelicanUserDto>();
        Assert.NotNull(result);
        Assert.Equal("Алексей", result.Name);
        Assert.Equal("Козлов", result.LastName);
        Assert.Equal("Алексеевич", result.Patronymic);
    }

    [Fact]
    public async Task Database_initializer_creates_pelican_tables_and_is_idempotent()
    {
        await using var host = await CreateHostAsync(ensureCreated: false);

        await PelicanDataDatabaseInitializer.ApplyMigrationsAsync(host.Server.Services);
        await PelicanDataDatabaseInitializer.ApplyMigrationsAsync(host.Server.Services);

        await using var scope = host.Server.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PelicanDataDbContext>();
        var tableNames = await GetTableNamesAsync(context);

        Assert.Contains("pelican_users_users", tableNames);
        Assert.Contains("pelican_users_refresh_tokens", tableNames);
        Assert.Contains("pelican_event_editor_file_names", tableNames);
        Assert.DoesNotContain("jos_content", tableNames);
        Assert.DoesNotContain("jos_sections", tableNames);

        var fileNameTable = tableNames.Single(name => name == "pelican_event_editor_file_names");
        var fileNameTableDefinition = await GetColumnDefinitionAsync(context, fileNameTable, "Name");
        Assert.Contains("COLLATE NOCASE", fileNameTableDefinition, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<string> GetColumnDefinitionAsync(PelicanDataDbContext context, string table, string column)
    {
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = $table";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "$table";
        parameter.Value = table;
        command.Parameters.Add(parameter);
        var definition = (string?)await command.ExecuteScalarAsync();
        Assert.NotNull(definition);
        Assert.Contains(column, definition, StringComparison.OrdinalIgnoreCase);
        return definition;
    }

    [Fact]
    public async Task Service_key_is_limited_to_exact_internal_methods_and_routes()
    {
        await using var host = await CreateHostAsync();
        await AddUserAsync(host, "User", TestPhone);
        using var allowed = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/users/credentials")
        {
            Content = JsonContent.Create(new CredentialLookupRequest("1234567890"))
        };
        allowed.Headers.Add("X-Pelican-Service-Key", ServiceKey);
        using var allowedResponse = await host.Client.SendAsync(allowed);
        Assert.Equal(HttpStatusCode.OK, allowedResponse.StatusCode);
        Assert.Contains("test-password-hash", await allowedResponse.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var forbidden = new HttpRequestMessage(HttpMethod.Get, "/api/pelican-data/users");
        forbidden.Headers.Add("X-Pelican-Service-Key", ServiceKey);
        using var forbiddenResponse = await host.Client.SendAsync(forbidden);
        Assert.Equal(HttpStatusCode.Unauthorized, forbiddenResponse.StatusCode);

        using var wrongMethod = new HttpRequestMessage(HttpMethod.Get, "/api/pelican-data/users/credentials");
        wrongMethod.Headers.Add("X-Pelican-Service-Key", ServiceKey);
        using var wrongMethodResponse = await host.Client.SendAsync(wrongMethod);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongMethodResponse.StatusCode);

        using var adminExists = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/users/admin-exists")
        {
            Content = JsonContent.Create(new { })
        };
        adminExists.Headers.Add("X-Pelican-Service-Key", ServiceKey);
        using var adminExistsResponse = await host.Client.SendAsync(adminExists);
        Assert.Equal(HttpStatusCode.OK, adminExistsResponse.StatusCode);
        Assert.Equal("false", await adminExistsResponse.Content.ReadAsStringAsync());

        using var adminExistsWithoutKey = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/users/admin-exists");
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.SendAsync(adminExistsWithoutKey)).StatusCode);

        using var unknownInternalPath = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/refresh-tokens/not-a-route");
        unknownInternalPath.Headers.Add("X-Pelican-Service-Key", ServiceKey);
        using var unknownResponse = await host.Client.SendAsync(unknownInternalPath);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownResponse.StatusCode);
    }

    [Fact]
    public async Task Service_key_routes_reject_invalid_key_and_never_authorize_user_crud()
    {
        await using var host = await CreateHostAsync();
        using var invalidCredential = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/users/credentials")
        {
            Content = JsonContent.Create(new CredentialLookupRequest(TestPhone))
        };
        invalidCredential.Headers.Add("X-Pelican-Service-Key", "invalid-test-key");
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.SendAsync(invalidCredential)).StatusCode);

        using var serviceKeyOnCrud = new HttpRequestMessage(HttpMethod.Get, "/api/pelican-data/users");
        serviceKeyOnCrud.Headers.Add("X-Pelican-Service-Key", ServiceKey);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.SendAsync(serviceKeyOnCrud)).StatusCode);
    }

    [Fact]
    public async Task Bootstrap_admin_requires_service_key_and_is_idempotent_without_jwt()
    {
        await using var host = await CreateHostAsync();
        var adminId = Guid.NewGuid();
        var adminRequest = new CreatePelicanUserRequest(adminId, "Bootstrap", "Admin", string.Empty,
            "bootstrap@example.test", "1234567899", null, "password-hash", "Admin", DateTime.UtcNow);

        using var unauthorized = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/users/bootstrap-admin")
        {
            Content = JsonContent.Create(new BootstrapAdminRequest(adminRequest))
        };
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.SendAsync(unauthorized)).StatusCode);

        using var first = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/users/bootstrap-admin")
        {
            Content = JsonContent.Create(new BootstrapAdminRequest(adminRequest))
        };
        first.Headers.Add("X-Pelican-Service-Key", ServiceKey);
        Assert.Equal(HttpStatusCode.Created, (await host.Client.SendAsync(first)).StatusCode);

        using var second = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/users/bootstrap-admin")
        {
            Content = JsonContent.Create(new BootstrapAdminRequest(adminRequest with { PasswordHash = "different-hash" }))
        };
        second.Headers.Add("X-Pelican-Service-Key", ServiceKey);
        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.SendAsync(second)).StatusCode);
        await using var scope = host.Server.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PelicanDataDbContext>();
        Assert.Equal("password-hash", (await context.Users.SingleAsync(user => user.Id == adminId)).PasswordHash);
    }

    [Fact]
    public async Task Admin_exists_route_returns_json_boolean_and_requires_service_key()
    {
        await using var host = await CreateHostAsync();
        using var unauthorized = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/users/admin-exists")
        {
            Content = JsonContent.Create(new { })
        };
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.SendAsync(unauthorized)).StatusCode);

        using var authorized = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/users/admin-exists")
        {
            Content = JsonContent.Create(new { })
        };
        authorized.Headers.Add("X-Pelican-Service-Key", ServiceKey);
        using var response = await host.Client.SendAsync(authorized);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("false", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Last_admin_delete_returns_conflict_problem_without_deleting_admin()
    {
        await using var host = await CreateHostAsync();
        var user = await AddUserAsync(host, "Admin");
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/pelican-data/users/{user.Id}");
        request.Headers.Authorization = Bearer(CreateToken(user.Id, "Admin"));

        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("единственного администратора", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        await using var scope = host.Server.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PelicanDataDbContext>();
        Assert.True(await context.Users.AnyAsync(candidate => candidate.Id == user.Id));
    }

    [Fact]
    public async Task User_jwt_can_access_file_names_and_health_is_anonymous()
    {
        await using var host = await CreateHostAsync();
        var user = await AddUserAsync(host, "User");
        using var health = await host.Client.GetAsync("/api/info");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/pelican-data/file-names");
        request.Headers.Authorization = Bearer(CreateToken(user.Id, "User"));
        using var response = await host.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Duplicate_values_and_invalid_payloads_return_problem_details()
    {
        await using var host = await CreateHostAsync();
        var admin = await AddUserAsync(host, "Admin");
        using var duplicate = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/file-names")
        {
            Content = JsonContent.Create(new CreatePelicanFileNameRequest(new string('x', 256)))
        };
        duplicate.Headers.Authorization = Bearer(CreateToken(admin.Id, "Admin"));

        using var invalidResponse = await host.Client.SendAsync(duplicate);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        Assert.Equal("application/problem+json", invalidResponse.Content.Headers.ContentType?.MediaType);

        using var first = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/file-names")
        {
            Content = JsonContent.Create(new CreatePelicanFileNameRequest("unique-name"))
        };
        first.Headers.Authorization = Bearer(CreateToken(admin.Id, "Admin"));
        Assert.Equal(HttpStatusCode.Created, (await host.Client.SendAsync(first)).StatusCode);

        using var duplicateName = new HttpRequestMessage(HttpMethod.Post, "/api/pelican-data/file-names")
        {
            Content = JsonContent.Create(new CreatePelicanFileNameRequest("unique-name"))
        };
        duplicateName.Headers.Authorization = Bearer(CreateToken(admin.Id, "Admin"));
        using var conflictResponse = await host.Client.SendAsync(duplicateName);
        Assert.Equal(HttpStatusCode.Conflict, conflictResponse.StatusCode);
        Assert.Equal("application/problem+json", conflictResponse.Content.Headers.ContentType?.MediaType);
    }

    private static async Task<TestHost> CreateHostAsync(bool ensureCreated = true)
    {
        var connection = new SqliteConnection($"Data Source=pelican-tests-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        await connection.OpenAsync();
        var builder = new HostBuilder()
            .ConfigureWebHost(webHost => webHost
            .UseTestServer()
            .ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["JwtSettings:Secret"] = JwtSecret,
                ["JwtSettings:Issuer"] = "Pelican.Users",
                ["JwtSettings:Audience"] = "Pelican.Users.Client",
                ["ServiceAuthentication:Key"] = ServiceKey
            }))
            .ConfigureTestServices(services =>
            {
                services.AddSingleton(connection);
                services.AddDbContext<PelicanDataDbContext>(options => options
                    .UseSqlite(connection)
                    // This test runs the MySQL migration against SQLite; their provider-specific models differ.
                    .ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning)));
                services.AddScoped<IPelicanDataStorage, PelicanDataStorage>();
                services.AddSingleton<ILogService, LogService>();
                services.AddSingleton<Serilog.ILogger>(new LoggerConfiguration().CreateLogger());
                services.AddControllers().AddApplicationPart(typeof(PelicanDataController).Assembly);
                services.AddScoped<IPelicanDataStorage, PelicanDataStorage>();
            })
            .Configure(app =>
            {
                app.UseMiddleware<PelicanDataExceptionMiddleware>();
                app.UseMiddleware<JwtAuthorizationMiddleware>();
                app.UseRouting();
                app.UseEndpoints(endpoints =>
                {
                    endpoints.MapControllers();
                    endpoints.MapGet("/test/principal", (HttpContext context) => Results.Text(
                        $"{context.Items["UserId"]}|{context.User.FindFirst(ClaimTypes.Role)?.Value}"));
                });
            }));

        var host = await builder.StartAsync();
        var server = host.GetTestServer();
        var client = server.CreateClient();
        if (ensureCreated)
        {
            await using var scope = server.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<PelicanDataDbContext>().Database.EnsureCreatedAsync();
        }
        return new TestHost(host, server, client, connection);
    }

    private static async Task<HashSet<string>> GetTableNamesAsync(PelicanDataDbContext context)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table'";
        if (command.Connection!.State != System.Data.ConnectionState.Open)
            await command.Connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) names.Add(reader.GetString(0));
        return names;
    }
    

    private static async Task<PelicanUserEntity> AddUserAsync(TestHost host, string role, string? phone = null)
    {
        var user = new PelicanUserEntity
        {
            Id = Guid.NewGuid(), Name = "Test", LastName = "User", Patronymic = "",
            Email = $"{Guid.NewGuid():N}@example.test", Phone = phone ?? $"{Random.Shared.NextInt64(1000000000, 9999999999)}",
            PasswordHash = "test-password-hash", Role = role, CreatedAt = DateTime.UtcNow
        };
        await using var scope = host.Server.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PelicanDataDbContext>();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private static string CreateToken(Guid userId, string role, DateTime? expires = null, string? secret = null)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, "1234567890"),
            new Claim(ClaimTypes.Role, role)
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret ?? JwtSecret));
        var token = new JwtSecurityToken("Pelican.Users", "Pelican.Users.Client", claims,
            expires: expires ?? DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static System.Net.Http.Headers.AuthenticationHeaderValue Bearer(string token) =>
        new("Bearer", token);

    private sealed class TestHost : IAsyncDisposable
    {
        private readonly IHost host;
        private readonly SqliteConnection connection;

        public TestHost(IHost host, TestServer server, HttpClient client, SqliteConnection connection)
        {
            this.host = host;
            Server = server;
            Client = client;
            this.connection = connection;
        }

        public TestServer Server { get; }
        public HttpClient Client { get; }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            Server.Dispose();
            await host.StopAsync();
            host.Dispose();
            await connection.DisposeAsync();
        }
    }
}