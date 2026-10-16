using Microsoft.AspNetCore.Mvc;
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
        return Ok(new
        {
            name = "Tools",
            version = "0.0.1",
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
