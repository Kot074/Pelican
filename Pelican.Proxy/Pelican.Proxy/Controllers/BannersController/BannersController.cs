using Microsoft.AspNetCore.Mvc;
using Pelican.Proxy.DTOs;
using Pelican.Proxy.Services.BannersService;

namespace Pelican.Proxy.Controllers.BannersController;

/// <summary>
/// Контроллер для работы с афишами
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class BannersController(IBannersService bannersService) : ControllerBase
{
    /// <summary>
    /// Получение списка афиш для указанной стороны
    /// </summary>
    /// <param name="side">80 - левая сторона, 74 - правая сторона</param>
    [HttpGet]
    public async Task<ActionResult<List<BannerDto>>> GetBanners([FromQuery] int side = 80)
    {
        var banners = await bannersService.GetBannersAsync(side);
        return Ok(banners);
    }

    /// <summary>
    /// Получение афиши по ID
    /// </summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<BannerDto>> GetBannerById(Guid id)
    {
        var banner = await bannersService.GetBannerByIdAsync(id);
        if (banner == null)
            return NotFound();

        return Ok(banner);
    }

    /// <summary>
    /// Создание новой афиши
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<BannerDto>> CreateBanner([FromBody] BannerCreateDto dto)
    {
        var banner = await bannersService.CreateBannerAsync(dto);
        return CreatedAtAction(nameof(GetBannerById), new { id = banner.Id }, banner);
    }

    /// <summary>
    /// Обновление афиши
    /// </summary>
    [HttpPut("{id}")]
    public async Task<ActionResult<BannerDto>> UpdateBanner(Guid id, [FromBody] BannerUpdateDto dto)
    {
        try
        {
            var banner = await bannersService.UpdateBannerAsync(id, dto);
            return banner is null ? NotFound() : Ok(banner);
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            return Conflict("Афиша изменилась. Обновите страницу и повторите попытку.");
        }
    }

    /// <summary>
    /// Удаление афиши
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteBanner(Guid id)
    {
        var result = await bannersService.DeleteBannerAsync(id);
        if (!result)
            return NotFound();

        return NoContent();
    }

    /// <summary>
    /// Миграция существующих афиш — добавление GUID в HTML
    /// </summary>
    [HttpPost("migrate")]
    public async Task<ActionResult<int>> MigrateBanners()
    {
        var count = await bannersService.MigrateBannersAsync();
        return Ok(count);
    }
}
