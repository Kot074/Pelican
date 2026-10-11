namespace Pelican.VectorMySQLProxy.DTOs;

/// <summary>
/// DTO для информации о текущем пользователе (ответ от Users-сервиса)
/// </summary>
public record CurrentUserDto(
    Guid UserId,
    string Phone,
    string Role,
    string Name,
    string LastName,
    string Patronymic
);
