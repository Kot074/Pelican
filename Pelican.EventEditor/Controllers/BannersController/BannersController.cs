using Microsoft.AspNetCore.Mvc;
using Pelican.Banners.DTOs;
using Pelican.Banners.Services.BannersService;

namespace Pelican.Banners.Controllers.BannersController;

[ApiController]
[Route("api/banners")]
public class BannersController(IBannersService bannersService, ILogger<BannersController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<BannerDto>>> GetBanners([FromQuery] int side = 80)
    {
        try
        {
            var banners = await bannersService.GetBannersAsync(side);
            return Ok(banners);
        }
        catch (HttpRequestException ex)
        {
            var statusCode = ex.StatusCode ?? System.Net.HttpStatusCode.BadGateway;
            logger.LogError("Banner dependency request failed with status {StatusCode}, error category {ErrorCategory}, type {ErrorType}, TraceId={TraceId}",
                (int)statusCode,
                ex.InnerException is OperationCanceledException ? "Timeout" : "HttpRequest",
                ex.GetType().Name,
                System.Diagnostics.Activity.Current?.TraceId.ToString());
            return StatusCode((int)statusCode, new { error = $"Banner dependency request failed with status {(int)statusCode}", status = (int)statusCode });
        }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<BannerDto>> GetBannerById(Guid id)
    {
        try
        {
            var banner = await bannersService.GetBannerByIdAsync(id);
            if (banner == null) return NotFound();
            return Ok(banner);
        }
        catch (HttpRequestException ex)
        {
            var statusCode = ex.StatusCode ?? System.Net.HttpStatusCode.BadGateway;
            logger.LogError("Banner dependency request failed with status {StatusCode} and error type {ErrorType}", (int)statusCode, ex.GetType().Name);
            return StatusCode((int)statusCode, new { error = $"Banner dependency request failed with status {(int)statusCode}", status = (int)statusCode });
        }
    }

    [HttpPost]
    public async Task<ActionResult<BannerDto>> CreateBanner([FromBody] BannerCreateDto dto)
    {
        try
        {
            var banner = await bannersService.CreateBannerAsync(dto);
            return CreatedAtAction(nameof(GetBannerById), new { id = banner.Id }, banner);
        }
        catch (HttpRequestException ex)
        {
            var statusCode = ex.StatusCode ?? System.Net.HttpStatusCode.BadGateway;
            logger.LogError("Banner dependency request failed with status {StatusCode} and error type {ErrorType}", (int)statusCode, ex.GetType().Name);
            return StatusCode((int)statusCode, new { error = $"Banner dependency request failed with status {(int)statusCode}", status = (int)statusCode });
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<BannerDto>> UpdateBanner(Guid id, [FromBody] BannerUpdateDto dto)
    {
        try
        {
            var banner = await bannersService.UpdateBannerWithSideCheckAsync(id, dto);
            if (banner == null) return NotFound();
            return Ok(banner);
        }
        catch (HttpRequestException ex)
        {
            var statusCode = ex.StatusCode ?? System.Net.HttpStatusCode.BadGateway;
            logger.LogError("Banner dependency request failed with status {StatusCode} and error type {ErrorType}", (int)statusCode, ex.GetType().Name);
            return StatusCode((int)statusCode, new { error = $"Banner dependency request failed with status {(int)statusCode}", status = (int)statusCode });
        }
        catch (InvalidOperationException ex)
        {
            logger.LogError("Banner update operation failed after prior step; error type {ErrorType}, TraceId={TraceId}",
                ex.GetType().Name, System.Diagnostics.Activity.Current?.TraceId.ToString());
            return StatusCode(500, new { error = "Banner update operation failed", status = 500 });
        }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteBanner(Guid id)
    {
        try
        {
            var result = await bannersService.DeleteBannerAsync(id);
            if (!result) return NotFound();
            return NoContent();
        }
        catch (HttpRequestException ex)
        {
            var statusCode = ex.StatusCode ?? System.Net.HttpStatusCode.BadGateway;
            logger.LogError("Banner dependency request failed with status {StatusCode} and error type {ErrorType}", (int)statusCode, ex.GetType().Name);
            return StatusCode((int)statusCode, new { error = $"Banner dependency request failed with status {(int)statusCode}", status = (int)statusCode });
        }
    }

    [HttpPost("migrate")]
    public async Task<ActionResult<int>> MigrateBanners()
    {
        try
        {
            var count = await bannersService.MigrateBannersAsync();
            return Ok(count);
        }
        catch (HttpRequestException ex)
        {
            var statusCode = ex.StatusCode ?? System.Net.HttpStatusCode.BadGateway;
            logger.LogError("Banner dependency request failed with status {StatusCode} and error type {ErrorType}", (int)statusCode, ex.GetType().Name);
            return StatusCode((int)statusCode, new { error = "Banner dependency request failed", status = (int)statusCode });
        }
    }
}
