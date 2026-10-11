namespace Pelican.Users.Services.LogService;

public interface ILogService
{
    Task<byte[]> GetLogFileAsync(DateTime date);
    Task<string> GetLogFilePathAsync(DateTime date);
}
