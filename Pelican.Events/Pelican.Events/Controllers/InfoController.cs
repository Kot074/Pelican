using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Models;
using Pelican.Events.Services.LogService;
using System.Reflection;

namespace Pelican.Events.Controllers;

[Route("api/[controller]")]
[ApiController]
[AllowAnonymous]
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
        var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString()
            ?? "0.0.0";

        var response = new InfoResponse
        {
            Name = "Pelican.Events",
            Version = version,
            Description = "Event management service for Pelican platform",
            Timestamp = DateTime.UtcNow
        };

        return Ok(response);
    }

    [HttpGet("logs/{date:regex(^\\d{{4}}-\\d{{2}}-\\d{{2}}$)}")]
    public async Task<IActionResult> GetLog(string date, CancellationToken cancellationToken)
    {
        if (!DateTime.TryParseExact(
                date,
                "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out var parsedDate))
        {
            return BadRequest();
        }

        try
        {
            var fileBytes = await _logService.GetLogFileAsync(parsedDate, cancellationToken);
            return File(fileBytes, "text/plain", $"log-{parsedDate:yyyyMMdd}.txt");
        }
        catch (FileNotFoundException)
        {
            return NotFound(new
            {
                type = "https://tools.ietf.org/html/rfc9110#section-15.5.5",
                title = "Not Found",
                status = 404,
                traceId = HttpContext.TraceIdentifier
            });
        }
    }
}
