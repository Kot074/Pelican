using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pelican.Users.Services.LogService;
using System.Reflection;

namespace Pelican.Users.Controllers.InfoController;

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
        var versionString = version != null ? $"{version.Major}.{version.Minor}.{version.Build}" : "1.0.0";
        return Ok(new
        {
            Name = "Pelican Users Service",
            Version = versionString,
            Description = "User Management Service for the Pelican ecosystem",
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
            return NotFound($"No log file found for {date:yyyyMMdd}");
        }
    }
}
