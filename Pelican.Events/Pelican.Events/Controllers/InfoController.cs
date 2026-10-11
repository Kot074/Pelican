using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Models;
using System.Reflection;

namespace Pelican.Events.Controllers;

[Route("api/[controller]")]
[ApiController]
[AllowAnonymous]
public class InfoController : ControllerBase
{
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
    public IActionResult GetLog(string date)
    {
        var logFilePath = Path.Combine("Logs", $"log-{date}.txt");

        if (!System.IO.File.Exists(logFilePath))
        {
            return NotFound(new
            {
                type = "https://tools.ietf.org/html/rfc9110#section-15.5.5",
                title = "Not Found",
                status = 404,
                traceId = HttpContext.TraceIdentifier
            });
        }

        var content = System.IO.File.ReadAllText(logFilePath);
        return Content(content, "text/plain");
    }
}
