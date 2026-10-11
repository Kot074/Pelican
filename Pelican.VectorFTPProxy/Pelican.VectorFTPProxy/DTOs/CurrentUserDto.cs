namespace Pelican.VectorFTPProxy.DTOs;

/// <summary>
/// Данные текущего пользователя из JWT токена
/// </summary>
public record CurrentUserDto(
    Guid UserId,
    string Phone,
    string Role,
    string Name,
    string LastName,
    string Patronymic
);
