using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pelican.VectorFTPProxy.Services.LogService;
using System.Reflection;

namespace Pelican.VectorFTPProxy.Controllers.InfoController;

/// <summary>
/// Контроллер мониторинга состояния сервиса
/// </summary>
[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class InfoController(ILogService logService) : ControllerBase
{
    /// <summary>
    /// Получение информации о сервисе
    /// </summary>
    [HttpGet]
    public IActionResult GetServiceInfo()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        var versionString = version != null ? $"{version.Major}.{version.Minor}.{version.Build}" : "0.0.1";

        return Ok(new
        {
            Name = "Pelican VectorFTPProxy",
            Version = versionString,
            Description = "FTP proxy service for site file management",
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// Получение файла логов за указанную дату
    /// </summary>
    /// <param name="date">Дата в формате yyyy-MM-dd</param>
    [HttpGet("logs/{date:datetime}")]
    public async Task<IActionResult> GetLogFile(DateTime date)
    {
        try
        {
            var fileBytes = await logService.GetLogFileAsync(date);
            var fileName = $"log_{date:yyyyMMdd}.txt";
            return File(fileBytes, "text/plain", fileName);
        }
        catch (FileNotFoundException)
        {
            return NotFound($"No log file found for {date:yyyy-MM-dd}");
        }
    }
}
