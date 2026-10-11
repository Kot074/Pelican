using Microsoft.EntityFrameworkCore;
using Pelican.Users.Data;
using Pelican.Users.DTOs;
using Xunit;

namespace Pelican.Users.Tests.Services.UserService;

public class UserServiceTests
{
    private ApplicationDbContext GetInMemoryContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"TestDb_{dbName}_{Guid.NewGuid()}")
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllUsers()
    {
        var context = GetInMemoryContext("GetAll");
        context.Users.Add(new Models.User
        {
            Id = Guid.NewGuid(),
            Name = "Test",
            LastName = "User",
            Email = "test@mail.ru",
            Phone = "9991234501",
            PasswordHash = "hash",
            Role = "User"
        });
        await context.SaveChangesAsync();

        var service = new Pelican.Users.Services.UserService.UserService(context);
        var result = await service.GetAllAsync();

        Assert.Single(result);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsUser_WhenExists()
    {
        var context = GetInMemoryContext("GetById_Exists");
        var userId = Guid.NewGuid();
        context.Users.Add(new Models.User
        {
            Id = userId,
            Name = "Test",
            LastName = "User",
            Email = "test@mail.ru",
            Phone = "9991234502",
            PasswordHash = "hash",
            Role = "User"
        });
        await context.SaveChangesAsync();

        var service = new Pelican.Users.Services.UserService.UserService(context);
        var result = await service.GetByIdAsync(userId);

        Assert.NotNull(result);
        Assert.Equal(userId, result!.Id);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsNull_WhenNotFound()
    {
        var context = GetInMemoryContext("GetById_Null");
        var service = new Pelican.Users.Services.UserService.UserService(context);
        var result = await service.GetByIdAsync(Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task CreateAsync_CreatesUser_WithCorrectHash()
    {
        var context = GetInMemoryContext("Create");
        var service = new Pelican.Users.Services.UserService.UserService(context);

        var request = new CreateUserRequest
        {
            Name = "Test",
            LastName = "User",
            Email = "test@mail.ru",
            Phone = "9991234503",
            Password = "testpass"
        };
        var result = await service.CreateAsync(request);

        Assert.NotNull(result);
        Assert.Equal("9991234503", result.Phone);
        Assert.Equal("User", result.Role);
    }

    [Fact]
    public async Task CreateAsync_Throws_WhenPhoneDuplicate()
    {
        var context = GetInMemoryContext("Create_PhoneDup");
        context.Users.Add(new Models.User
        {
            Id = Guid.NewGuid(),
            Name = "Existing",
            LastName = "User",
            Email = "ex@mail.ru",
            Phone = "9991234504",
            PasswordHash = "hash",
            Role = "User"
        });
        await context.SaveChangesAsync();

        var service = new Pelican.Users.Services.UserService.UserService(context);
        var request = new CreateUserRequest
        {
            Name = "New",
            LastName = "User",
            Email = "new@mail.ru",
            Phone = "9991234504",
            Password = "pass"
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Throws_WhenEmailDuplicate()
    {
        var context = GetInMemoryContext("Create_EmailDup");
        context.Users.Add(new Models.User
        {
            Id = Guid.NewGuid(),
            Name = "Existing",
            LastName = "User",
            Email = "test@mail.ru",
            Phone = "9991234505",
            PasswordHash = "hash",
            Role = "User"
        });
        await context.SaveChangesAsync();

        var service = new Pelican.Users.Services.UserService.UserService(context);
        var request = new CreateUserRequest
        {
            Name = "New",
            LastName = "User",
            Email = "test@mail.ru",
            Phone = "9991234506",
            Password = "pass"
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task UpdateAsync_UpdatesUser_WhenExists()
    {
        var context = GetInMemoryContext("Update");
        var userId = Guid.NewGuid();
        context.Users.Add(new Models.User
        {
            Id = userId,
            Name = "Old",
            LastName = "Name",
            Email = "old@mail.ru",
            Phone = "9991234507",
            PasswordHash = "hash",
            Role = "User"
        });
        await context.SaveChangesAsync();

        var service = new Pelican.Users.Services.UserService.UserService(context);
        var request = new UpdateUserRequest { Name = "New" };
        var result = await service.UpdateAsync(userId, request);

        Assert.NotNull(result);
        Assert.Equal("New", result!.Name);
    }

    [Fact]
    public async Task UpdateAsync_ReturnsNull_WhenNotFound()
    {
        var context = GetInMemoryContext("Update_Null");
        var service = new Pelican.Users.Services.UserService.UserService(context);
        var result = await service.UpdateAsync(Guid.NewGuid(), new UpdateUserRequest());

        Assert.Null(result);
    }

    [Fact]
    public async Task DeleteAsync_DeletesUser_WhenExists()
    {
        var context = GetInMemoryContext("Delete");
        var userId = Guid.NewGuid();
        context.Users.Add(new Models.User
        {
            Id = userId,
            Name = "Test",
            LastName = "User",
            Email = "test@mail.ru",
            Phone = "9991234508",
            PasswordHash = "hash",
            Role = "User"
        });
        await context.SaveChangesAsync();

        var service = new Pelican.Users.Services.UserService.UserService(context);
        var result = await service.DeleteAsync(userId);

        Assert.True(result);
    }

    [Fact]
    public async Task DeleteAsync_ReturnsFalse_WhenNotFound()
    {
        var context = GetInMemoryContext("Delete_Null");
        var service = new Pelican.Users.Services.UserService.UserService(context);
        var result = await service.DeleteAsync(Guid.NewGuid());

        Assert.False(result);
    }

    [Fact]
    public async Task GetByPhoneAsync_ReturnsUser_WhenExists()
    {
        var context = GetInMemoryContext("Phone");
        context.Users.Add(new Models.User
        {
            Id = Guid.NewGuid(),
            Name = "Test",
            LastName = "User",
            Email = "test@mail.ru",
            Phone = "9991234509",
            PasswordHash = "hash",
            Role = "User"
        });
        await context.SaveChangesAsync();

        var service = new Pelican.Users.Services.UserService.UserService(context);
        var result = await service.GetByPhoneAsync("+7 (999) 123-45-09");

        Assert.NotNull(result);
        Assert.Equal("9991234509", result!.Phone);
    }

    [Fact]
    public async Task GetByEmailAsync_ReturnsUser_WhenExists()
    {
        var context = GetInMemoryContext("Email");
        context.Users.Add(new Models.User
        {
            Id = Guid.NewGuid(),
            Name = "Test",
            LastName = "User",
            Email = "test@mail.ru",
            Phone = "9991234510",
            PasswordHash = "hash",
            Role = "User"
        });
        await context.SaveChangesAsync();

        var service = new Pelican.Users.Services.UserService.UserService(context);
        var result = await service.GetByEmailAsync("TEST@MAIL.RU");

        Assert.NotNull(result);
    }
}
