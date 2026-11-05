using Moq;
using Pelican.Users.Common;
using Pelican.Users.DTOs;
using Pelican.Users.Services.ProxyDataService;
using Xunit;

namespace Pelican.Users.Tests.Services.UserService;

public sealed class UserServiceTests
{
    private readonly Mock<IProxyDataService> _proxy = new(MockBehavior.Strict);
    private Pelican.Users.Services.UserService.UserService CreateService() => new(_proxy.Object);

    private static ProxyUserDto User(Guid? id = null, string phone = "9991234501", string email = "test@mail.ru", string role = "User") =>
        new(id ?? Guid.NewGuid(), "Test", "User", string.Empty, email, phone, null, role, DateTime.UtcNow, null);

    [Fact]
    public async Task GetAllAsync_ReturnsUsersOrderedByPhone()
    {
        _proxy.Setup(proxy => proxy.GetUsersAsync(default)).ReturnsAsync(new[] { User(phone: "2"), User(phone: "1") });
        var result = (await CreateService().GetAllAsync()).ToArray();
        Assert.Equal("1", result[0].Phone);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsNullWhenMissing()
    {
        var id = Guid.NewGuid();
        _proxy.Setup(proxy => proxy.GetUserAsync(id, default)).ReturnsAsync((ProxyUserDto?)null);
        Assert.Null(await CreateService().GetByIdAsync(id));
    }

    [Fact]
    public async Task CreateAsync_HashesPasswordAndNormalizesPhone()
    {
        var request = new CreateUserRequest { Name = "Test", LastName = "User", Email = "test@mail.ru", Phone = "9991234503", Password = "secret" };
        _proxy.Setup(proxy => proxy.CreateUserAsync(It.Is<ProxyCreateUserRequest>(item =>
            item.Phone == request.Phone && item.PasswordHash == PasswordHasher.Hash(request.Password)), default))
            .ReturnsAsync((ProxyCreateUserRequest item, CancellationToken _) => User(phone: item.Phone, email: item.Email));
        var result = await CreateService().CreateAsync(request);
        Assert.Equal(request.Phone, result.Phone);
    }

    [Fact]
    public async Task UpdateAsync_SendsOnlyChangedFieldsToProxy()
    {
        var user = User();
        _proxy.Setup(proxy => proxy.GetUserAsync(user.Id, default)).ReturnsAsync(user);
        _proxy.Setup(proxy => proxy.UpdateUserAsync(user.Id,
            It.Is<ProxyUpdateUserRequest>(update => update.Name == "Changed" && update.Email == null && update.Phone == null && update.PasswordHash == null), default))
            .ReturnsAsync(user with { Name = "Changed" });

        var result = await CreateService().UpdateAsync(user.Id, new UpdateUserRequest { Name = "Changed" });

        Assert.Equal("Changed", result!.Name);
    }

    [Fact]
    public async Task GetByEmailAsync_UsesProxyEmailQuery()
    {
        var user = User();
        _proxy.Setup(proxy => proxy.GetUserByEmailAsync(user.Email, default)).ReturnsAsync(user);

        var result = await CreateService().GetByEmailAsync(user.Email);

        Assert.Equal(user.Id, result!.Id);
    }

    [Fact]
    public async Task UpdateAsync_RejectsSelfRoleChange()
    {
        var user = User();
        _proxy.Setup(proxy => proxy.GetUserAsync(user.Id, default)).ReturnsAsync(user);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateService().UpdateAsync(user.Id, new UpdateUserRequest { Role = "Admin" }, user.Id));
    }

    [Fact]
    public async Task DeleteAsync_RejectsSelfDelete()
    {
        var user = User();
        _proxy.Setup(proxy => proxy.GetUserAsync(user.Id, default)).ReturnsAsync(user);
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().DeleteAsync(user.Id, user.Id));
    }

    [Fact]
    public async Task DeleteAsync_DelegatesAtomicAdminConstraintToProxy()
    {
        var user = User(role: "Admin");
        _proxy.Setup(proxy => proxy.GetUserAsync(user.Id, default)).ReturnsAsync(user);
        _proxy.Setup(proxy => proxy.DeleteUserAsync(user.Id, default)).ThrowsAsync(new InvalidOperationException("Нельзя удалить единственного администратора в системе"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().DeleteAsync(user.Id));
    }

    [Fact]
    public async Task GetByPhoneAsync_NormalizesPhone()
    {
        var user = User(phone: "9991234509");
        _proxy.Setup(proxy => proxy.GetCredentialsAsync(user.Phone, default)).ReturnsAsync(
            new ProxyUserCredentialDto(user.Id, user.Name, user.LastName, user.Patronymic, user.Email,
                user.Phone, user.Birthday, "hash", user.Role, user.CreatedAt, user.UpdatedAt));
        var result = await CreateService().GetByPhoneAsync("+7 (999) 123-45-09");
        Assert.Equal(user.Phone, result!.Phone);
    }
}