using Microsoft.Extensions.Logging;
using Pelican.Banners.DTOs;

namespace Pelican.Banners.Services.AuthService;

/// <summary>
/// Сервис для валидации JWT токена через Users-сервис
/// </summary>
public interface IJwtValidationService
{
    /// <summary>
    /// Проверяет JWT токен через Users-сервис
    /// </summary>
    /// <param name="token">JWT токен</param>
    /// <returns>Информация о пользователе, если токен валиден; null — если токен невалиден</returns>
    Task<CurrentUserDto?> ValidateTokenAsync(string token);
}
