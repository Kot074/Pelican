using Microsoft.EntityFrameworkCore;
using Pelican.Users.Common;
using Pelican.Users.Data;
using Pelican.Users.DTOs;
using Pelican.Users.Models;

namespace Pelican.Users.Services.UserService;

public class UserService : IUserService
{
    private readonly ApplicationDbContext _context;

    public UserService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<UserDto>> GetAllAsync()
    {
        var users = await _context.Users.OrderBy(u => u.Phone).ToListAsync();
        return users.Select(MapToDto);
    }

    public async Task<UserDto?> GetByIdAsync(Guid id)
    {
        var user = await _context.Users.FindAsync(id);
        return user == null ? null : MapToDto(user);
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request)
    {
        var normalizedPhone = PhoneNormalizer.Normalize(request.Phone);

        if (await _context.Users.AnyAsync(u => u.Phone == normalizedPhone))
            throw new InvalidOperationException($"User with phone {request.Phone} already exists.");

        if (await _context.Users.AnyAsync(u => EF.Functions.Like(u.Email, request.Email)))
            throw new InvalidOperationException($"User with email {request.Email} already exists.");

        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            LastName = request.LastName,
            Patronymic = request.Patronymic,
            Email = request.Email,
            Phone = normalizedPhone,
            PasswordHash = PasswordHasher.Hash(request.Password),
            Role = request.Role,
            Birthday = request.Birthday,
            CreatedAt = DateTime.UtcNow
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        return MapToDto(user);
    }

    public async Task<UserDto?> UpdateAsync(Guid id, UpdateUserRequest request, Guid? actorUserId = null)
    {
        var user = await _context.Users.FindAsync(id);
        if (user == null) return null;

        if (!string.IsNullOrWhiteSpace(request.Role) && actorUserId.HasValue &&
            user.Id == actorUserId.Value && request.Role != user.Role)
        {
            throw new InvalidOperationException("Пользователь не может изменить свою собственную роль");
        }

        if (!string.IsNullOrWhiteSpace(request.Phone))
        {
            var normalizedPhone = PhoneNormalizer.Normalize(request.Phone);
            var existing = await _context.Users.AnyAsync(u => u.Phone == normalizedPhone && u.Id != id);
            if (existing)
                throw new InvalidOperationException($"Phone {request.Phone} is already taken.");
            user.Phone = normalizedPhone;
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var existing = await _context.Users.AnyAsync(u => EF.Functions.Like(u.Email, request.Email) && u.Id != id);
            if (existing)
                throw new InvalidOperationException($"Email {request.Email} is already taken.");
            user.Email = request.Email;
        }

        if (!string.IsNullOrWhiteSpace(request.Name)) user.Name = request.Name;
        if (!string.IsNullOrWhiteSpace(request.LastName)) user.LastName = request.LastName;
        if (!string.IsNullOrWhiteSpace(request.Patronymic)) user.Patronymic = request.Patronymic;
        if (!string.IsNullOrWhiteSpace(request.Password)) user.PasswordHash = PasswordHasher.Hash(request.Password);
        if (!string.IsNullOrWhiteSpace(request.Role)) user.Role = request.Role;
        if (request.Birthday.HasValue) user.Birthday = request.Birthday.Value;

        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return MapToDto(user);
    }

    public async Task<bool> DeleteAsync(Guid id, Guid? actorUserId = null)
    {
        var user = await _context.Users.FindAsync(id);
        if (user == null) return false;

        if (actorUserId.HasValue && user.Id == actorUserId.Value)
        {
            throw new InvalidOperationException("Пользователь не может удалить сам себя");
        }

        if (user.Role == "Admin")
        {
            var adminCount = await _context.Users.CountAsync(u => u.Role == "Admin");
            if (adminCount <= 1)
                throw new InvalidOperationException("Нельзя удалить единственного администратора в системе");
        }

        _context.Users.Remove(user);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<UserDto?> GetByPhoneAsync(string phone)
    {
        var normalizedPhone = PhoneNormalizer.Normalize(phone);
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Phone == normalizedPhone);
        return user == null ? null : MapToDto(user);
    }

    public async Task<UserDto?> GetByEmailAsync(string email)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => EF.Functions.Like(u.Email, email));
        return user == null ? null : MapToDto(user);
    }

    private static UserDto MapToDto(User user) => new()
    {
        Id = user.Id,
        Name = user.Name,
        LastName = user.LastName,
        Patronymic = user.Patronymic,
        Email = user.Email,
        Phone = user.Phone,
        Birthday = user.Birthday,
        Role = user.Role,
        CreatedAt = user.CreatedAt,
        UpdatedAt = user.UpdatedAt
    };
}
