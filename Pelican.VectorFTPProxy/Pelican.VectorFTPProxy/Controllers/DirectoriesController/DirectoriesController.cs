using Microsoft.AspNetCore.Mvc;
using Pelican.VectorFTPProxy.DTOs;
using Pelican.VectorFTPProxy.Services.FtpService;

namespace Pelican.VectorFTPProxy.Controllers.DirectoriesController;

/// <summary>
/// Контроллер для управления каталогами через FTP
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class DirectoriesController(IFtpService ftpService) : ControllerBase
{
    /// <summary>
    /// Проверить существование каталога
    /// </summary>
    /// <param name="path">Путь к каталогу</param>
    [HttpGet("exists")]
    public async Task<ActionResult<bool>> Exists([FromQuery] string path)
    {
        var exists = await ftpService.DirectoryExistsAsync(path);
        return Ok(exists);
    }

    /// <summary>
    /// Создать каталог
    /// </summary>
    /// <param name="dto">DTO с путём каталога</param>
    [HttpPost]
    public async Task<ActionResult<bool>> Create([FromBody] DirectoryCreateDto dto)
    {
        var result = await ftpService.CreateDirectoryAsync(dto.Path);
        if (!result)
        {
            return BadRequest($"Failed to create directory: {dto.Path}");
        }
        return Created();
    }

    /// <summary>
    /// Удалить каталог
    /// </summary>
    /// <param name="path">Путь к каталогу</param>
    [HttpDelete]
    public async Task<ActionResult> Delete([FromQuery] string path)
    {
        var result = await ftpService.DeleteDirectoryAsync(path);
        if (!result)
        {
            return NotFound($"Directory not found or cannot be deleted: {path}");
        }
        return NoContent();
    }

    /// <summary>
    /// Получить дочерние элементы указанного каталога
    /// </summary>
    /// <param name="path">Путь к каталогу. Для корня использовать path=/</param>
    [HttpGet("children")]
    public async Task<ActionResult<List<DirectoryEntryDto>>> GetChildren([FromQuery] string path)
    {
        var children = await ftpService.GetChildrenAsync(path);
        return Ok(children);
    }
}
