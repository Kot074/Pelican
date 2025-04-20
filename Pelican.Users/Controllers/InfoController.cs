using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Pelican.Contracts.Dto.Info;

namespace Pelican.Users.Controllers;

/// <summary>
/// Контроллер для Получения информации о сервисе.
/// </summary>
[Route("api/[controller]")]
public class InfoController : ControllerBase
{
    /// <summary>
    /// Возвращает текущую информацию о сервисе.
    /// </summary>
    /// <returns>Информация о сервисе.</returns>
    [HttpGet]
    public IActionResult Get()
    {
        var version  = Assembly.GetExecutingAssembly().GetName().Version;
        var info = new ServiceInfoDto()
        {
            Service = Assembly.GetExecutingAssembly().GetName().Name ?? string.Empty,
            Version = version != null ? $"{version.Major}.{version.Minor}.{version.Build}" : string.Empty,
        };
        
        return Ok(info);
    }
}