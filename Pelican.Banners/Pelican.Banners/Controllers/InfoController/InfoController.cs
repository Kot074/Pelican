using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pelican.Banners.Services.LogService;
using System.Reflection;

namespace Pelican.Banners.Controllers.InfoController;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class InfoController : ControllerBase
{
    private readonly ILogService _logService;

    public InfoController(ILogService logService)
    {
        _logService = logService;
    }

    [HttpGet]
    public ActionResult<object> GetInfo()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        var versionString = version != null ? $"{version.Major}.{version.Minor}.{version.Build}" : "0.0.1";
        return Ok(new
        {
            Name = "Banners",
            Version = versionString,
            Description = "Banner Management Service for the Pelican ecosystem",
            Timestamp = DateTime.UtcNow
        });
    }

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
            return NotFound($"No log file found for {date:yyyy-MM-dd}");
        }
    }
}
