using Microsoft.AspNetCore.Mvc;
using Pelican.VectorFTPProxy.DTOs;
using Pelican.VectorFTPProxy.Services.FtpService;

namespace Pelican.VectorFTPProxy.Controllers.FilesController;

/// <summary>
/// Контроллер для управления файлами через FTP
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class FilesController(IFtpService ftpService) : ControllerBase
{
    /// <summary>
    /// Проверить существование файла
    /// </summary>
    /// <param name="path">Путь к файлу</param>
    [HttpGet("exists")]
    public async Task<ActionResult<bool>> Exists([FromQuery] string path)
    {
        var exists = await ftpService.FileExistsAsync(path);
        return Ok(exists);
    }

    /// <summary>
    /// Получить информацию о файле
    /// </summary>
    /// <param name="path">Путь к файлу</param>
    [HttpGet]
    public async Task<ActionResult<FileDto?>> Get([FromQuery] string path)
    {
        var file = await ftpService.GetFileAsync(path);
        if (file == null)
        {
            return NotFound($"File not found: {path}");
        }
        return Ok(file);
    }

    /// <summary>
    /// Скачать файл
    /// </summary>
    /// <param name="path">Путь к файлу</param>
    [HttpGet("download")]
    public async Task<IActionResult> Download([FromQuery] string path)
    {
        var stream = await ftpService.DownloadFileAsync(path);
        if (stream == null)
        {
            return NotFound($"File not found: {path}");
        }

        var fileName = Path.GetFileName(path);
        return File(stream, "application/octet-stream", fileName);
    }

    /// <summary>
    /// Загрузить файл
    /// </summary>
    /// <param name="path">Путь к файлу на FTP-сервере</param>
    [HttpPost]
    public async Task<ActionResult<bool>> Upload([FromQuery] string path)
    {
        if (Request.Body == null || !Request.Body.CanRead)
        {
            return BadRequest("No file content provided");
        }

        var result = await ftpService.UploadFileAsync(path, Request.Body);
        if (!result)
        {
            return BadRequest($"Failed to upload file: {path}");
        }
        return Created();
    }

    /// <summary>
    /// Удалить файл
    /// </summary>
    /// <param name="path">Путь к файлу</param>
    [HttpDelete]
    public async Task<ActionResult> Delete([FromQuery] string path)
    {
        var result = await ftpService.DeleteFileAsync(path);
        if (!result)
        {
            return NotFound($"File not found or cannot be deleted: {path}");
        }
        return NoContent();
    }
}
