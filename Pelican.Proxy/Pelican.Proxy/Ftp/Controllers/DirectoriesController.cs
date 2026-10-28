using Microsoft.AspNetCore.Mvc;
using Pelican.Proxy.Ftp.DTOs;
using Pelican.Proxy.Ftp.Services.FtpService;

namespace Pelican.Proxy.Controllers.DirectoriesController;

/// <summary>
/// РљРѕРЅС‚СЂРѕР»Р»РµСЂ РґР»СЏ СѓРїСЂР°РІР»РµРЅРёСЏ РєР°С‚Р°Р»РѕРіР°РјРё С‡РµСЂРµР· FTP
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class DirectoriesController(IFtpService ftpService) : ControllerBase
{
    /// <summary>
    /// РџСЂРѕРІРµСЂРёС‚СЊ СЃСѓС‰РµСЃС‚РІРѕРІР°РЅРёРµ РєР°С‚Р°Р»РѕРіР°
    /// </summary>
    /// <param name="path">РџСѓС‚СЊ Рє РєР°С‚Р°Р»РѕРіСѓ</param>
    [HttpGet("exists")]
    public async Task<ActionResult<bool>> Exists([FromQuery] string path)
    {
        var exists = await ftpService.DirectoryExistsAsync(path);
        return Ok(exists);
    }

    /// <summary>
    /// РЎРѕР·РґР°С‚СЊ РєР°С‚Р°Р»РѕРі
    /// </summary>
    /// <param name="dto">DTO СЃ РїСѓС‚С‘Рј РєР°С‚Р°Р»РѕРіР°</param>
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
    /// РЈРґР°Р»РёС‚СЊ РєР°С‚Р°Р»РѕРі
    /// </summary>
    /// <param name="path">РџСѓС‚СЊ Рє РєР°С‚Р°Р»РѕРіСѓ</param>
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
    /// РџРѕР»СѓС‡РёС‚СЊ РґРѕС‡РµСЂРЅРёРµ СЌР»РµРјРµРЅС‚С‹ СѓРєР°Р·Р°РЅРЅРѕРіРѕ РєР°С‚Р°Р»РѕРіР°
    /// </summary>
    /// <param name="path">РџСѓС‚СЊ Рє РєР°С‚Р°Р»РѕРіСѓ. Р”Р»СЏ РєРѕСЂРЅСЏ РёСЃРїРѕР»СЊР·РѕРІР°С‚СЊ path=/</param>
    [HttpGet("children")]
    public async Task<ActionResult<List<DirectoryEntryDto>>> GetChildren([FromQuery] string path)
    {
        var children = await ftpService.GetChildrenAsync(path);
        return Ok(children);
    }
}
