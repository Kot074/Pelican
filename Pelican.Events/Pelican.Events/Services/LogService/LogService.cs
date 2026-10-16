namespace Pelican.Events.Services.LogService;

/// <summary>
/// Reads rolling log files produced by Serilog.
/// </summary>
public sealed class LogService : ILogService
{
    private readonly string _logDirectory;

    public LogService(IWebHostEnvironment environment, IConfiguration configuration)
    {
        var configuredDirectory = configuration["AppSettings:LogFilePath"];
        _logDirectory = Path.GetFullPath(
            string.IsNullOrWhiteSpace(configuredDirectory) ? "Logs" : configuredDirectory,
            environment.ContentRootPath);
    }

    public async Task<byte[]> GetLogFileAsync(DateTime date, CancellationToken cancellationToken = default)
    {
        var fileName = $"log-{date:yyyyMMdd}.txt";
        var filePath = Path.Combine(_logDirectory, fileName);

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Log file not found for {date:yyyy-MM-dd}", filePath);
        }

        return await File.ReadAllBytesAsync(filePath, cancellationToken);
    }
}