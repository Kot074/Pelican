using Pelican.Proxy.Services.LogService;
using Serilog;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class LogServiceTests
{
    [Fact]
    public async Task GetLogFileAsync_reads_daily_file_using_serilog_rolling_name()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"pelican-proxy-logs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var expectedContent = "Proxy daily log content";
        var date = new DateTime(2026, 11, 7);
        var filePath = Path.Combine(directory, "log-20261107.txt");
        await File.WriteAllTextAsync(filePath, expectedContent);

        using var logger = new LoggerConfiguration().CreateLogger();
        var service = new LogService(logger, new TestOptionsMonitor(new AppSettings { LogFilePath = directory }));

        try
        {
            var actualContent = await service.GetLogFileAsync(date);

            Assert.Equal(expectedContent, System.Text.Encoding.UTF8.GetString(actualContent));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class TestOptionsMonitor(AppSettings currentValue) : Microsoft.Extensions.Options.IOptionsMonitor<AppSettings>
    {
        public AppSettings CurrentValue { get; } = currentValue;

        public AppSettings Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<AppSettings, string?> listener) => null;
    }
}