using System.IdentityModel.Tokens.Jwt;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pelican.Users.Common;
using Pelican.Users.Data;
using Pelican.Users.Models;
using Xunit;

namespace Pelican.Users.Tests.Services.AuthService;

public class AuthServiceTests
{
    private ApplicationDbContext GetInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"TestDbAuth_{Guid.NewGuid()}")
            .Options;
        return new ApplicationDbContext(options);
    }

    private Pelican.Users.Services.AuthService.AuthService CreateService(ApplicationDbContext context)
    {
        var jwtSettings = new JwtSettings
        {
            Secret = "TestSecretKey123456789012345678901234",
            Issuer = "Pelican.Users",
            Audience = "Pelican.Users.Client",
            AccessExpirationMinutes = 60,
            RefreshExpirationDays = 7
        };
        return new Pelican.Users.Services.AuthService.AuthService(context, Options.Create(jwtSettings));
    }

    [Fact]
    public async Task AuthenticateAsync_ReturnsToken_WhenCredentialsValid()
    {
        var context = GetInMemoryContext();
        var hash = PasswordHasher.Hash("123456");
        context.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Name = "Test",
            LastName = "User",
            Email = "test@mail.ru",
            Phone = "9991234520",
            PasswordHash = hash,
            Role = "Admin"
        });
        await context.SaveChangesAsync();

        var service = CreateService(context);
        var result = await service.AuthenticateAsync("9991234520", "123456");

        Assert.NotNull(result);
        Assert.NotEmpty(result!.Token);
        Assert.Equal("Admin", result.Role);
    }

    [Fact]
    public async Task AuthenticateAsync_ReturnsNull_WhenCredentialsInvalid()
    {
        var context = GetInMemoryContext();
        context.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Name = "Test",
            LastName = "User",
            Email = "test@mail.ru",
            Phone = "9991234521",
            PasswordHash = PasswordHasher.Hash("correct"),
            Role = "User"
        });
        await context.SaveChangesAsync();

        var service = CreateService(context);
        var result = await service.AuthenticateAsync("9991234521", "wrong");

        Assert.Null(result);
    }

    [Fact]
    public async Task GenerateTokenAsync_GeneratesValidToken()
    {
        var context = GetInMemoryContext();
        var service = CreateService(context);
        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = "Test",
            LastName = "User",
            Email = "test@mail.ru",
            Phone = "9991234522",
            PasswordHash = "hash",
            Role = "Admin"
        };

        var token = await service.GenerateTokenAsync(user);

        Assert.NotEmpty(token);
        Assert.NotNull(new JwtSecurityTokenHandler().ReadJwtToken(token));
    }

    [Fact]
    public async Task GetCurrentUserAsync_ReturnsUserWithFullInfo()
    {
        var context = GetInMemoryContext();
        var userId = Guid.NewGuid();
        context.Users.Add(new User
        {
            Id = userId,
            Name = "Test",
            LastName = "User",
            Patronymic = "Petrovich",
            Email = "test@mail.ru",
            Phone = "9991234523",
            PasswordHash = "hash",
            Role = "Admin"
        });
        await context.SaveChangesAsync();

        var service = CreateService(context);
        var result = await service.GetCurrentUserAsync(userId);

        Assert.NotNull(result);
        Assert.Equal("Test", result!.Name);
        Assert.Equal("User", result.LastName);
        Assert.Equal("Admin", result.Role);
    }
}
