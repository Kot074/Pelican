namespace Pelican.VectorMySQLProxy.Services.LogService;

/// <summary>
/// Сервис для логирования критических действий и получения логов
/// </summary>
public interface ILogService
{
    /// <summary>
    /// Логирование информационного сообщения
    /// </summary>
    void LogInformation(string message, string context = "");

    /// <summary>
    /// Логирование предупреждения
    /// </summary>
    void LogWarning(string message, string context = "");

    /// <summary>
    /// Логирование ошибки
    /// </summary>
    void LogError(string message, Exception? ex = null, string context = "");

    /// <summary>
    /// Получить логи за указанную дату
    /// </summary>
    /// <param name="date">Дата для получения логов</param>
    /// <returns>Массив записей логов</returns>
    Task<List<LogEntry>> GetLogsAsync(DateTime date);

    /// <summary>
    /// Получить файл логов за указанную дату как массив байт
    /// </summary>
    /// <param name="date">Дата для получения логов</param>
    /// <returns>Массив байт файла логов</returns>
    Task<byte[]> GetLogFileAsync(DateTime date);
}

/// <summary>
/// Запись лога
/// </summary>
public record LogEntry(
    DateTime Timestamp,
    string Level,
    string Message,
    string? Exception,
    string? Context
);
