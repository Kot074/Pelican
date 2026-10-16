namespace Pelican.Events.Services.LogService;

/// <summary>
/// Provides access to the service's rolling log files.
/// </summary>
public interface ILogService
{
    /// <summary>
    /// Reads the log file for the specified date.
    /// </summary>
    /// <param name="date">Date whose log file should be read.</param>
    /// <param name="cancellationToken">Token used to cancel the file read.</param>
    /// <returns>The log file contents as bytes.</returns>
    /// <exception cref="FileNotFoundException">The log file for the date does not exist.</exception>
    Task<byte[]> GetLogFileAsync(DateTime date, CancellationToken cancellationToken = default);
}