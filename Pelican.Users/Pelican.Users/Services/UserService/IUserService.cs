using Microsoft.EntityFrameworkCore;
using Pelican.Users.Common;
using Pelican.Users.Data;
using Pelican.Users.DTOs;
using Pelican.Users.Models;

namespace Pelican.Users.Services.UserService;

public interface IUserService
{
    Task<IEnumerable<UserDto>> GetAllAsync();
    Task<UserDto?> GetByIdAsync(Guid id);
    Task<UserDto> CreateAsync(CreateUserRequest request);
    Task<UserDto?> UpdateAsync(Guid id, UpdateUserRequest request, Guid? actorUserId = null);
    Task<bool> DeleteAsync(Guid id, Guid? actorUserId = null);
    Task<UserDto?> GetByPhoneAsync(string phone);
    Task<UserDto?> GetByEmailAsync(string email);
}
