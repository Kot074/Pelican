using Pelican.Events.Models;

namespace Pelican.Events.Services;

public interface IJwtValidationService
{
    Task<CurrentUserDto?> ValidateTokenAsync(string token);
}
