namespace Pelican.VectorMySQLProxy.DTOs;

/// <summary>
/// Информация о сервисе
/// </summary>
public record ServiceInfoDto(
    string Name,
    string Version,
    string Environment,
    DateTime Timestamp
);
