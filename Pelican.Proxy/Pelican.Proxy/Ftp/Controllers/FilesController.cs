using Microsoft.AspNetCore.Mvc;
using Pelican.Proxy.Ftp.DTOs;
using Pelican.Proxy.Ftp.Services.FtpService;

namespace Pelican.Proxy.Controllers.FilesController;

/// <summary>
/// РљРѕРЅС‚СЂРѕР»Р»РµСЂ РґР»СЏ СѓРїСЂР°РІР»РµРЅРёСЏ С„Р°Р№Р»Р°РјРё С‡РµСЂРµР· FTP
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class FilesController(IFtpService ftpService) : ControllerBase
{
    /// <summary>
    /// РџСЂРѕРІРµСЂРёС‚СЊ СЃСѓС‰РµСЃС‚РІРѕРІР°РЅРёРµ С„Р°Р№Р»Р°
    /// </summary>
    /// <param name="path">РџСѓС‚СЊ Рє С„Р°Р№Р»Сѓ</param>
    [HttpGet("exists")]
    public async Task<ActionResult<bool>> Exists([FromQuery] string path)
    {
        var exists = await ftpService.FileExistsAsync(path);
        return Ok(exists);
    }

    /// <summary>
    /// РџРѕР»СѓС‡РёС‚СЊ РёРЅС„РѕСЂРјР°С†РёСЋ Рѕ С„Р°Р№Р»Рµ
    /// </summary>
    /// <param name="path">РџСѓС‚СЊ Рє С„Р°Р№Р»Сѓ</param>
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
    /// РЎРєР°С‡Р°С‚СЊ С„Р°Р№Р»
    /// </summary>
    /// <param name="path">РџСѓС‚СЊ Рє С„Р°Р№Р»Сѓ</param>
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
    /// Р—Р°РіСЂСѓР·РёС‚СЊ С„Р°Р№Р»
    /// </summary>
    /// <param name="path">РџСѓС‚СЊ Рє С„Р°Р№Р»Сѓ РЅР° FTP-СЃРµСЂРІРµСЂРµ</param>
    [HttpPost]
    public async Task<ActionResult<bool>> Upload([FromQuery] string path, [FromQuery] bool overwrite = true)
    {
        if (Request.Body == null || !Request.Body.CanRead)
        {
            return BadRequest("No file content provided");
        }

        var result = await ftpService.UploadFileAsync(path, Request.Body, overwrite, HttpContext.RequestAborted);
        if (result == FileUploadResult.AlreadyExists)
        {
            return Conflict();
        }

        if (result != FileUploadResult.Uploaded)
        {
            return BadRequest($"Failed to upload file: {path}");
        }
        return Created();
    }

    /// <summary>
    /// РЈРґР°Р»РёС‚СЊ С„Р°Р№Р»
    /// </summary>
    /// <param name="path">РџСѓС‚СЊ Рє С„Р°Р№Р»Сѓ</param>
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
