using Microsoft.Extensions.Options;

namespace Pelican.Tools.Services.LogService;

/// <summary>
/// Настройки приложения.
/// </summary>
public class AppSettings
{
    public string LogFilePath { get; set; } = "Logs";
}

/// <summary>
/// Реализация сервиса чтения файлов логов.
/// </summary>
public class LogService : ILogService
{
    private readonly string _logFilePath;

    public LogService(IOptionsMonitor<AppSettings> options)
    {
        _logFilePath = options.CurrentValue.LogFilePath;
    }

    public async Task<byte[]> GetLogFileAsync(DateTime date)
    {
        var fileName = $"log-{date:yyyyMMdd}.txt";
        var filePath = Path.Combine(_logFilePath, fileName);

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Log file not found for {date:yyyy-MM-dd}", filePath);
        }

        return await File.ReadAllBytesAsync(filePath);
    }
}