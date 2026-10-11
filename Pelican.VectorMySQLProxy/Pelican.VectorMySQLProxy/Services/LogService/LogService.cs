using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Serilog;
using Serilog.Events;
using ILogger = Serilog.ILogger;

namespace Pelican.VectorMySQLProxy.Services.LogService;

/// <summary>
/// Реализация сервиса логирования
/// </summary>
public class LogService : ILogService
{
    private readonly ILogger _logger;
    private readonly string _logFilePath;

    public LogService(
        ILogger logger,
        IOptionsMonitor<AppSettings> options)
    {
        _logger = logger.ForContext<LogService>();
        _logFilePath = options.CurrentValue.LogFilePath;
    }

    public void LogInformation(string message, string context = "")
    {
        if (!string.IsNullOrEmpty(context))
            _logger.Information("[{Context}] {Message}", context, message);
        else
            _logger.Information(message);
    }

    public void LogWarning(string message, string context = "")
    {
        if (!string.IsNullOrEmpty(context))
            _logger.Warning("[{Context}] {Message}", context, message);
        else
            _logger.Warning(message);
    }

    public void LogError(string message, Exception? ex = null, string context = "")
    {
        if (!string.IsNullOrEmpty(context))
            _logger.Error(ex, "[{Context}] {Message}", context, message);
        else
            _logger.Error(ex, message);
    }

    public async Task<List<LogEntry>> GetLogsAsync(DateTime date)
    {
        var logs = new List<LogEntry>();

        // Формируем имя файла логов для указанной даты
        var logFileName = $"log_{date:yyyyMMdd}.txt";
        var logFilePath = Path.Combine(_logFilePath, logFileName);

        if (!File.Exists(logFilePath))
        {
            return logs;
        }

        var lines = await File.ReadAllLinesAsync(logFilePath);
        var pattern = @"^(\d{4}-\d{2}-\d{2}\s\d{2}:\d{2}:\d{2}\.\d{3}\s[+-]\d{4})\s\[(\w+)\]\s(.*)$";

        foreach (var line in lines)
        {
            var match = Regex.Match(line, pattern);
            if (match.Success)
            {
                var timestamp = DateTime.TryParse(match.Groups[1].Value, out var ts) ? ts : DateTime.MinValue;
                var level = match.Groups[2].Value;
                var rest = match.Groups[3].Value;

                // Извлекаем контекст из формата [Context] Message
                var contextMatch = Regex.Match(rest, @"^\[([^\]]+)\]\s(.*)$");
                var context = string.Empty;
                var message = rest;

                if (contextMatch.Success)
                {
                    context = contextMatch.Groups[1].Value;
                    message = contextMatch.Groups[2].Value;
                }

                logs.Add(new LogEntry(timestamp, level, message, null, context));
            }
        }

        return logs;
    }

    public async Task<byte[]> GetLogFileAsync(DateTime date)
    {
        var logFileName = $"log_{date:yyyyMMdd}.txt";
        var logFilePath = Path.Combine(_logFilePath, logFileName);

        if (!File.Exists(logFilePath))
        {
            throw new FileNotFoundException($"Log file not found for {date:yyyy-MM-dd}");
        }

        return await File.ReadAllBytesAsync(logFilePath);
    }
}

/// <summary>
/// Настройки приложения
/// </summary>
public class AppSettings
{
    public string LogFilePath { get; set; } = "Logs";
}
