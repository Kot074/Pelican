namespace Pelican.Events.Services.LogService;

/// <summary>
/// Сервис для получения файлов логов.
/// </summary>
public interface ILogService
{
    /// <summary>
    /// Получает файл логов за указанную дату.
    /// </summary>
    /// <param name="date">Дата для получения логов.</param>
    /// <returns>Содержимое файла логов.</returns>
    /// <exception cref="FileNotFoundException">Файл логов за указанную дату отсутствует.</exception>
    Task<byte[]> GetLogFileAsync(DateTime date, CancellationToken cancellationToken = default);
}