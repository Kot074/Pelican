using Microsoft.Extensions.Options;
using Pelican.Users.Common;

namespace Pelican.Users.Services.LogService;

public class LogService : ILogService
{
    private readonly string _logDirectory;

    public LogService(IOptions<LogSettings> logSettings)
    {
        _logDirectory = logSettings.Value.LogDirectory;
    }

    public async Task<byte[]> GetLogFileAsync(DateTime date)
    {
        var path = GetLogFilePath(date);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Log file not found for date {date:yyyy-MM-dd}");

        return await File.ReadAllBytesAsync(path);
    }

    public async Task<string> GetLogFilePathAsync(DateTime date)
    {
        var path = GetLogFilePath(date);
        return path;
    }

    private string GetLogFilePath(DateTime date)
    {
        Directory.CreateDirectory(_logDirectory);
        return Path.Combine(_logDirectory, $"log-{date:yyyyMMdd}.txt");
    }
}
