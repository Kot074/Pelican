using Microsoft.AspNetCore.Mvc;
using System.Reflection;
using Pelican.Tools.Services.LogService;

namespace Pelican.Tools.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InfoController : ControllerBase
{
    private readonly ILogService _logService;

    public InfoController(ILogService logService)
    {
        _logService = logService;
    }

    [HttpGet]
    public IActionResult Get()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "unknown";

        return Ok(new
        {
            name = "Tools",
            version,
            description = "Tools Service for the Pelican ecosystem",
            timestamp = DateTime.UtcNow.ToString("o")
        });
    }

    /// <summary>
    /// Получить файл логов за указанную дату.
    /// </summary>
    /// <param name="date">Дата в формате yyyy-MM-dd.</param>
    [HttpGet("logs/{date:datetime}")]
    public async Task<IActionResult> GetLogFile(DateTime date)
    {
        try
        {
            var fileBytes = await _logService.GetLogFileAsync(date);
            var fileName = $"log-{date:yyyyMMdd}.txt";
            return File(fileBytes, "text/plain", fileName);
        }
        catch (FileNotFoundException)
        {
            return NotFound($"Log file not found for {date:yyyy-MM-dd}");
        }
    }
}
