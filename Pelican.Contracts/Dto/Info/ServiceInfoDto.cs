namespace Pelican.Contracts.Dto.Info;

/// <summary>
/// Информация о сервисе.
/// </summary>
public class ServiceInfoDto
{
    /// <summary>
    /// Название сервиса.
    /// </summary>
    public string Service { get; set; } = null!;

    /// <summary>
    /// Версия сервиса.
    /// </summary>
    public string Version { get; set; } = null!;
}