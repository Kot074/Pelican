using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Models;
using Pelican.Events.Services.LogService;

namespace Pelican.EventEditor.Controllers;

[ApiController]
[Route("api/info")]
public sealed class InfoController(ILogService logService) : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "unknown";

        return Ok(new InfoResponse
        {
            Name = "Pelican.EventEditor",
            Version = version,
            Description = "Unified event, banner, archive, and editor tools service",
            Timestamp = DateTime.UtcNow
        });
    }

    [HttpGet("logs/{date:regex(^\\d{{4}}-\\d{{2}}-\\d{{2}}$)}")]
    public async Task<IActionResult> GetLog(string date)
    {
        if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            return BadRequest();
        }

        try
        {
            var bytes = await logService.GetLogFileAsync(parsedDate);
            return File(bytes, "text/plain", $"log-{parsedDate:yyyyMMdd}.txt");
        }
        catch (FileNotFoundException)
        {
            return NotFound();
        }
    }
}