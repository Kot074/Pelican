using Pelican.Users.Common;
using Pelican.Users.DTOs;
using Pelican.Users.Models;
using Pelican.Users.Services.ProxyDataService;

namespace Pelican.Users.Services.UserService;

public class UserService(IProxyDataService proxyDataService) : IUserService
{
    public async Task<IEnumerable<UserDto>> GetAllAsync() =>
        (await proxyDataService.GetUsersAsync()).OrderBy(user => user.Phone).Select(MapToDto);

    public async Task<UserDto?> GetByIdAsync(Guid id)
    {
        var user = await proxyDataService.GetUserAsync(id);
        return user is null ? null : MapToDto(user);
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request)
    {
        var normalizedPhone = PhoneNormalizer.Normalize(request.Phone);
        var user = new User
        {
            Id = Guid.NewGuid(), Name = request.Name, LastName = request.LastName,
            Patronymic = request.Patronymic, Email = request.Email, Phone = normalizedPhone,
            PasswordHash = PasswordHasher.Hash(request.Password), Role = request.Role,
            Birthday = request.Birthday, CreatedAt = DateTime.UtcNow
        };
        return MapToDto(await proxyDataService.CreateUserAsync(ToCreateRequest(user)));
    }

    public async Task<UserDto?> UpdateAsync(Guid id, UpdateUserRequest request, Guid? actorUserId = null)
    {
        var current = await proxyDataService.GetUserAsync(id);
        if (current is null) return null;
        var user = new User
        {
            Id = current.Id, Name = current.Name, LastName = current.LastName, Patronymic = current.Patronymic,
            Email = current.Email, Phone = current.Phone, Birthday = current.Birthday,
            Role = current.Role, CreatedAt = current.CreatedAt, UpdatedAt = current.UpdatedAt
        };

        if (!string.IsNullOrWhiteSpace(request.Role) && actorUserId == user.Id && request.Role != user.Role)
            throw new InvalidOperationException("Пользователь не может изменить свою собственную роль");

        if (!string.IsNullOrWhiteSpace(request.Phone)) user.Phone = PhoneNormalizer.Normalize(request.Phone);
        if (!string.IsNullOrWhiteSpace(request.Email)) user.Email = request.Email;
        if (!string.IsNullOrWhiteSpace(request.Name)) user.Name = request.Name;
        if (!string.IsNullOrWhiteSpace(request.LastName)) user.LastName = request.LastName;
        if (!string.IsNullOrWhiteSpace(request.Patronymic)) user.Patronymic = request.Patronymic;
        if (!string.IsNullOrWhiteSpace(request.Password)) user.PasswordHash = PasswordHasher.Hash(request.Password);
        if (!string.IsNullOrWhiteSpace(request.Role)) user.Role = request.Role;
        if (request.Birthday.HasValue) user.Birthday = request.Birthday.Value;
        user.UpdatedAt = DateTime.UtcNow;

        var update = new ProxyUpdateUserRequest(
            IsSet(request.Name) ? user.Name : null,
            IsSet(request.LastName) ? user.LastName : null,
            IsSet(request.Patronymic) ? user.Patronymic : null,
            IsSet(request.Email) ? user.Email : null,
            IsSet(request.Phone) ? user.Phone : null,
            request.Birthday.HasValue ? user.Birthday : null,
            IsSet(request.Password) ? user.PasswordHash : null,
            IsSet(request.Role) ? user.Role : null, user.UpdatedAt.Value);
        try { return MapToDto(await proxyDataService.UpdateUserAsync(id, update)); }
        catch (KeyNotFoundException) { return null; }
        catch (InvalidOperationException exception) when (exception.Message is "Phone number already exists." or "Email address already exists.")
        {
            if (exception.Message == "Phone number already exists.")
                throw new InvalidOperationException($"Phone {request.Phone} is already taken.", exception);
            if (exception.Message == "Email address already exists.")
                throw new InvalidOperationException($"Email {request.Email} is already taken.", exception);
            throw;
        }
    }

    public async Task<bool> DeleteAsync(Guid id, Guid? actorUserId = null)
    {
        if (actorUserId == id) throw new InvalidOperationException("Пользователь не может удалить сам себя");
        try { return await proxyDataService.DeleteUserAsync(id); }
        catch (InvalidOperationException exception) when (exception.Message.Contains("единственного администратора", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Нельзя удалить единственного администратора в системе", exception);
        }
    }

    public async Task<UserDto?> GetByPhoneAsync(string phone)
    {
        var normalizedPhone = PhoneNormalizer.Normalize(phone);
        var user = await proxyDataService.GetCredentialsAsync(normalizedPhone);
        return user is null ? null : new UserDto
        {
            Id = user.Id, Name = user.Name, LastName = user.LastName, Patronymic = user.Patronymic,
            Email = user.Email, Phone = user.Phone, Birthday = user.Birthday, Role = user.Role,
            CreatedAt = user.CreatedAt, UpdatedAt = user.UpdatedAt
        };
    }

    public async Task<UserDto?> GetByEmailAsync(string email)
    {
        var user = await proxyDataService.GetUserByEmailAsync(email);
        return user is null ? null : MapToDto(user);
    }

    private static bool IsSet(string? value) => !string.IsNullOrWhiteSpace(value);

    private static ProxyCreateUserRequest ToCreateRequest(User user) => new(
        user.Id, user.Name, user.LastName, user.Patronymic, user.Email, user.Phone,
        user.Birthday, user.PasswordHash, user.Role, user.CreatedAt);

    private static UserDto MapToDto(ProxyUserDto user) => new()
    {
        Id = user.Id, Name = user.Name, LastName = user.LastName, Patronymic = user.Patronymic,
        Email = user.Email, Phone = user.Phone, Birthday = user.Birthday, Role = user.Role,
        CreatedAt = user.CreatedAt, UpdatedAt = user.UpdatedAt
    };
}