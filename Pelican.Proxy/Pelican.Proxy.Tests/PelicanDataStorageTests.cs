using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using MySql.EntityFrameworkCore.Extensions;
using Pelican.Proxy.Data;
using Pelican.Proxy.Models;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class PelicanDataStorageTests
{
    [Theory]
    [InlineData("company", 0)]
    [InlineData("456", 1)]
    [InlineData("recipient", 0)]
    [InlineData("Ivanov Ivan Ivanovich", 1)]
    [InlineData("Ivan Ivanov", 1)]
    [InlineData("Ivanov Ivan", 1)]
    [InlineData("101000  Ivanovich TEST@EXAMPLE.COM", 1)]
    [InlineData("Ivan 456", 1)]
    [InlineData("MOSC", 1)]
    [InlineData("Ivanov MOSC 456", 1)]
    [InlineData("Ivan PEtrov", 1, "Petrov")]
    [InlineData("Ivan", 2)]
    [InlineData("Petrov 456", 0)]
    [InlineData("   ", 2)]
    [InlineData("Ivan 999999", 0)]
    [InlineData("Ivanovich", 1)]
    [InlineData("101000", 1)]
    [InlineData("TEST@EXAMPLE.COM", 1)]
    public async Task Consumer_search_matches_every_term_within_one_card(string term, int count, string? lastName = null)
    {
        await using var database = await CreateContextAsync();
        database.Context.Add(new ConsumerEntity
        {
            Id = Guid.NewGuid(),
            LastName = "Ivanov",
            FirstName = "Ivan",
            Patronymic = "Ivanovich",
            PostalCode = "101000",
            City = "Moscow",
            Email = "test@example.com",
            Workplace = "Company",
            Recipient = "Recipient",
            Phones = [new() { Number = "123" }, new() { Number = "456" }]
        });
        database.Context.Add(new ConsumerEntity
        {
            Id = Guid.NewGuid(),
            LastName = "Petrov",
            FirstName = "Ivan",
            Patronymic = "Petrovich"
        });
        await database.Context.SaveChangesAsync();
        var controller = new ConsumerDataController(database.Context);

        var matches = await controller.List(term, CancellationToken.None);
        Assert.Equal(count, matches.Count);
        if (lastName is not null)
        {
            Assert.Equal(lastName, Assert.Single(matches).LastName);
        }

        var page = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(await controller.Page(term));
        var payload = System.Text.Json.JsonSerializer.SerializeToElement(page.Value);
        Assert.Equal(count, payload.GetProperty("total").GetInt32());
        Assert.Equal(count, payload.GetProperty("items").GetArrayLength());
        Assert.Empty(await controller.List("missing", CancellationToken.None));
    }


    [Fact]
    public async Task Model_maps_pelican_tables_without_renaming_joomla_tables()
    {
        await using var database = await CreateContextAsync();
        var context = database.Context;
        var model = context.Model;

        Assert.Equal("pelican_users_users", model.FindEntityType(typeof(PelicanUserEntity))!.GetTableName());
        Assert.Equal("pelican_users_refresh_tokens", model.FindEntityType(typeof(PelicanRefreshTokenEntity))!.GetTableName());
        Assert.Equal("pelican_event_editor_file_names", model.FindEntityType(typeof(PelicanFileNameEntity))!.GetTableName());
        var fileNameName = model.FindEntityType(typeof(PelicanFileNameEntity)!)!.FindProperty(nameof(PelicanFileNameEntity.Name))!;
        Assert.Null(fileNameName.FindAnnotation("MySQL:Collation")?.Value);
        Assert.Null(fileNameName.FindAnnotation("MySQL:Charset")?.Value);
        var userEntity = model.FindEntityType(typeof(PelicanUserEntity))!;
        Assert.Equal("utf8mb4", userEntity.FindProperty(nameof(PelicanUserEntity.Name))!.FindAnnotation("MySQL:Charset")?.Value);
        Assert.Equal("utf8mb4", userEntity.FindProperty(nameof(PelicanUserEntity.LastName))!.FindAnnotation("MySQL:Charset")?.Value);
        Assert.Equal("utf8mb4", userEntity.FindProperty(nameof(PelicanUserEntity.Patronymic))!.FindAnnotation("MySQL:Charset")?.Value);
        Assert.Contains(model.FindEntityType(typeof(PelicanUserEntity))!.GetIndexes(), index => index.IsUnique && index.Properties.Single().Name == nameof(PelicanUserEntity.Phone));
        Assert.Contains(model.FindEntityType(typeof(PelicanUserEntity))!.GetIndexes(), index => index.IsUnique && index.Properties.Single().Name == nameof(PelicanUserEntity.Email));
        Assert.Contains(model.FindEntityType(typeof(PelicanRefreshTokenEntity))!.GetIndexes(), index => index.IsUnique && index.Properties.Single().Name == nameof(PelicanRefreshTokenEntity.Token));
        Assert.Contains(model.FindEntityType(typeof(PelicanFileNameEntity))!.GetIndexes(), index => index.IsUnique && index.Properties.Single().Name == nameof(PelicanFileNameEntity.Name));
        Assert.Contains(model.FindEntityType(typeof(PelicanRefreshTokenEntity))!.GetForeignKeys(), foreignKey => foreignKey.DeleteBehavior == DeleteBehavior.Cascade);

        var joomlaModel = new ProxyDbContext(new DbContextOptionsBuilder<ProxyDbContext>().UseSqlite("Data Source=:memory:").Options).Model;
        Assert.Equal("jos_sections", joomlaModel.FindEntityType(typeof(JosSection))!.GetTableName());
        Assert.Equal("jos_categories", joomlaModel.FindEntityType(typeof(JosCategory))!.GetTableName());
        Assert.Equal("jos_content", joomlaModel.FindEntityType(typeof(JosContent))!.GetTableName());
        Assert.Equal("jos_content_frontpage", joomlaModel.FindEntityType(typeof(JosContentFrontpage))!.GetTableName());
        Assert.Equal("jos_modules", joomlaModel.FindEntityType(typeof(JosModule))!.GetTableName());
    }

    [Fact]
    public async Task Public_user_reads_do_not_expose_password_hash()
    {
        await using var database = await CreateContextAsync();
        var context = database.Context;
        context.Users.Add(User("Admin", "secret-hash"));
        await context.SaveChangesAsync();
        var storage = new PelicanDataStorage(context);

        var user = await storage.GetUserAsync(context.Users.Single().Id, CancellationToken.None);
        var credentials = await storage.GetCredentialsAsync("1234567890", CancellationToken.None);

        Assert.NotNull(user);
        Assert.DoesNotContain("PasswordHash", System.Text.Json.JsonSerializer.Serialize(user));
        Assert.Equal("secret-hash", credentials!.PasswordHash);
    }

    [Fact]
    public async Task User_storage_round_trips_cyrillic_names_without_changes()
    {
        await using var database = await CreateContextAsync();
        var user = User("Admin", "secret-hash");
        user.Name = "Алексей";
        user.LastName = "Козлов";
        user.Patronymic = "Алексеевич";
        database.Context.Users.Add(user);
        await database.Context.SaveChangesAsync();

        database.Context.ChangeTracker.Clear();
        var stored = await new PelicanDataStorage(database.Context)
            .GetUserAsync(user.Id, CancellationToken.None);

        Assert.NotNull(stored);
        Assert.Equal("Алексей", stored.Name);
        Assert.Equal("Козлов", stored.LastName);
        Assert.Equal("Алексеевич", stored.Patronymic);
    }

    [Fact]
    public async Task Credential_lookup_materializes_nullable_birthday_from_date_column()
    {
        await using var database = await CreateContextAsync();
        var user = User("Admin", "secret-hash");
        user.Birthday = new DateOnly(1990, 4, 17);
        database.Context.Users.Add(user);
        await database.Context.SaveChangesAsync();

        var credentials = await new PelicanDataStorage(database.Context)
            .GetCredentialsAsync(user.Phone, CancellationToken.None);

        Assert.NotNull(credentials);
        Assert.Equal(user.Birthday, credentials.Birthday);
        Assert.Equal(user.PasswordHash, credentials.PasswordHash);
    }

    [Fact]
    public async Task Refresh_rotation_replaces_active_token_atomically_and_rejects_replay()
    {
        await using var database = await CreateContextAsync();
        var context = database.Context;
        var user = User("Admin", "hash");
        var existing = RefreshToken(user.Id, "old-token");
        context.AddRange(user, existing);
        await context.SaveChangesAsync();
        var storage = new PelicanDataStorage(context);
        var request = Rotation("old-token", "Admin", user.Id, "new-token");

        var result = await storage.RotateRefreshTokenAsync(request, CancellationToken.None);
        var replay = await storage.RotateRefreshTokenAsync(request with
        {
            Replacement = request.Replacement with { Id = Guid.NewGuid(), Token = "replay-token" }
        }, CancellationToken.None);

        Assert.True(result.Rotated);
        Assert.Equal("new-token", result.RefreshToken!.Token);
        Assert.False(replay.Rotated);
        Assert.Equal(2, await context.RefreshTokens.CountAsync());
    }

    [Fact]
    public async Task Role_change_revokes_old_token_without_creating_replacement_or_returning_hash()
    {
        await using var database = await CreateContextAsync();
        var context = database.Context;
        var user = User("User", "secret-hash");
        context.AddRange(user, RefreshToken(user.Id, "old-token"));
        await context.SaveChangesAsync();
        var storage = new PelicanDataStorage(context);

        var result = await storage.RotateRefreshTokenAsync(Rotation("old-token", "Admin", user.Id, "new-token"), CancellationToken.None);

        Assert.True(result.RoleChanged);
        Assert.False(result.Rotated);
        Assert.Null(result.RefreshToken);
        Assert.DoesNotContain("PasswordHash", System.Text.Json.JsonSerializer.Serialize(result));
        Assert.Equal(1, await context.RefreshTokens.CountAsync());
        Assert.NotEqual(DateTime.MinValue, (await context.RefreshTokens.SingleAsync()).RevokedAt);
    }

    [Fact]
    public async Task Refresh_owner_mismatch_revokes_presented_token_without_creating_replacement()
    {
        await using var database = await CreateContextAsync();
        var context = database.Context;
        var user = User("Admin", "hash");
        context.AddRange(user, RefreshToken(user.Id, "owner-mismatch-token"));
        await context.SaveChangesAsync();
        var request = Rotation("owner-mismatch-token", "Admin", Guid.NewGuid(), "not-created");

        var result = await new PelicanDataStorage(context).RotateRefreshTokenAsync(request, CancellationToken.None);

        Assert.True(result.UserMismatch);
        Assert.False(result.Rotated);
        Assert.Null(result.RefreshToken);
        Assert.Single(await context.RefreshTokens.ToListAsync());
        Assert.NotEqual(DateTime.MinValue, (await context.RefreshTokens.SingleAsync()).RevokedAt);
    }

    [Fact]
    public async Task Seed_is_idempotent_and_last_admin_cannot_be_deleted()
    {
        await using var database = await CreateContextAsync();
        var context = database.Context;
        var user = User("Admin", "hash");
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var storage = new PelicanDataStorage(context);
        var seed = new SeedPelicanUsersRequest([new CreatePelicanUserRequest(user.Id, user.Name, user.LastName,
            user.Patronymic, user.Email, user.Phone, user.Birthday, user.PasswordHash, user.Role, user.CreatedAt)]);

        await storage.SeedUsersAsync(seed, CancellationToken.None);
        await Assert.ThrowsAsync<PelicanDataConflictException>(() => storage.DeleteUserAsync(user.Id, CancellationToken.None));

        Assert.Equal(1, await context.Users.CountAsync());
    }

    [Fact]
    public async Task Delete_user_removes_refresh_tokens_and_preserves_other_admin()
    {
        await using var database = await CreateContextAsync();
        var context = database.Context;
        var firstAdmin = User("Admin", "hash");
        var secondAdmin = User("Admin", "hash");
        secondAdmin.Phone = "9876543210";
        var token = RefreshToken(firstAdmin.Id, "delete-user-token");
        context.AddRange(firstAdmin, secondAdmin, token);
        await context.SaveChangesAsync();

        Assert.True(await new PelicanDataStorage(context).DeleteUserAsync(firstAdmin.Id, CancellationToken.None));

        Assert.False(await context.Users.AnyAsync(user => user.Id == firstAdmin.Id));
        Assert.True(await context.Users.AnyAsync(user => user.Id == secondAdmin.Id));
        Assert.False(await context.RefreshTokens.AnyAsync(item => item.Id == token.Id));
    }

    [Fact]
    public async Task Refresh_rotation_owner_mismatch_revokes_presented_token_without_creating_replacement()
    {
        await using var database = await CreateContextAsync();
        var context = database.Context;
        var user = User("Admin", "hash");
        context.AddRange(user, RefreshToken(user.Id, "active-token"));
        await context.SaveChangesAsync();
        var invalidRotation = Rotation("active-token", "Admin", Guid.NewGuid(), "replacement-token");

        var result = await new PelicanDataStorage(context).RotateRefreshTokenAsync(invalidRotation, CancellationToken.None);

        var active = await context.RefreshTokens.AsNoTracking().SingleAsync();
        Assert.Equal("active-token", active.Token);
        Assert.NotEqual(DateTime.MinValue, active.RevokedAt);
        Assert.True(result.UserMismatch);
        Assert.False(result.Rotated);
        Assert.Null(result.RefreshToken);
    }

    [Fact]
    public async Task File_name_storage_supports_crud_not_found_and_conflicts()
    {
        await using var database = await CreateContextAsync();
        var context = database.Context;
        var storage = new PelicanDataStorage(context);

        var created = await storage.CreateFileNameAsync(new CreatePelicanFileNameRequest("one"), CancellationToken.None);
        Assert.Equal("one", created.Name);
        await Assert.ThrowsAsync<PelicanDataConflictException>(
            () => storage.CreateFileNameAsync(new CreatePelicanFileNameRequest("one"), CancellationToken.None));

        var updated = await storage.UpdateFileNameAsync(created.Id, new UpdatePelicanFileNameRequest("two", DateTime.UtcNow), CancellationToken.None);
        Assert.Equal("two", updated!.Name);
        Assert.False(await storage.DeleteFileNameAsync(created.Id + 1, CancellationToken.None));
        Assert.True(await storage.DeleteFileNameAsync(created.Id, CancellationToken.None));
        Assert.Empty(await storage.GetFileNamesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Bootstrap_admin_creates_only_when_no_admin_exists()
    {
        await using var database = await CreateContextAsync();
        var context = database.Context;
        context.Users.Add(User("User", "regular-hash"));
        await context.SaveChangesAsync();
        var storage = new PelicanDataStorage(context);
        var candidate = User("Admin", "candidate-hash");
        candidate.Phone = "9876543210";
        var request = new CreatePelicanUserRequest(candidate.Id, candidate.Name, candidate.LastName, candidate.Patronymic,
            candidate.Email, candidate.Phone, candidate.Birthday, candidate.PasswordHash, candidate.Role, candidate.CreatedAt);

        Assert.True(await storage.BootstrapAdminAsync(request, CancellationToken.None));
        Assert.False(await storage.BootstrapAdminAsync(request with { PasswordHash = "replacement-hash" }, CancellationToken.None));

        var admin = await context.Users.SingleAsync(user => user.Role == "Admin");
        Assert.Equal("candidate-hash", admin.PasswordHash);
        Assert.Equal(2, await context.Users.CountAsync());
    }

    [Fact]
    public async Task Bootstrap_admin_rejects_non_admin_payload()
    {
        await using var database = await CreateContextAsync();
        var user = User("User", "hash");
        var request = new CreatePelicanUserRequest(user.Id, user.Name, user.LastName, user.Patronymic,
            user.Email, user.Phone, user.Birthday, user.PasswordHash, user.Role, user.CreatedAt);

        await Assert.ThrowsAsync<PelicanDataValidationException>(
            () => new PelicanDataStorage(database.Context).BootstrapAdminAsync(request, CancellationToken.None));
    }

    private static async Task<TestDatabase> CreateContextAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>()
            .UseSqlite(connection)
            .Options;
        var context = new PelicanDataDbContext(options);
        await context.Database.EnsureCreatedAsync();
        return new TestDatabase(connection, context);
    }

    private static PelicanUserEntity User(string role, string passwordHash) => new()
    {
        Id = Guid.NewGuid(), Name = "Test", LastName = "User", Patronymic = "", Email = $"{Guid.NewGuid():N}@example.test",
        Phone = "1234567890", PasswordHash = passwordHash, Role = role, CreatedAt = DateTime.UtcNow
    };

    private static PelicanRefreshTokenEntity RefreshToken(Guid userId, string token) => new()
    {
        Id = Guid.NewGuid(), UserId = userId, Token = token, UserIdRef = userId.ToString(),
        ExpiresAt = DateTime.UtcNow.AddDays(1), CreatedAt = DateTime.UtcNow, RevokedAt = DateTime.MinValue
    };

    private static RefreshTokenRotationRequest Rotation(string existingToken, string role, Guid userId, string replacementToken) => new(
        existingToken, role, userId, new CreatePelicanRefreshTokenRequest(Guid.NewGuid(), userId, replacementToken,
            userId.ToString(), DateTime.UtcNow.AddDays(1), DateTime.UtcNow));

    private sealed class TestDatabase(SqliteConnection connection, PelicanDataDbContext context) : IAsyncDisposable
    {
        public PelicanDataDbContext Context { get; } = context;

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}