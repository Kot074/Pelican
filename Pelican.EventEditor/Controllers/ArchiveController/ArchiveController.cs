using Microsoft.AspNetCore.Mvc;
using Pelican.Banners.DTOs;
using Pelican.Banners.Services.ArchiveService;

namespace Pelican.Banners.Controllers.ArchiveController;

[ApiController]
[Route("api/archive")]
public class ArchiveController : ControllerBase
{
    private readonly IArchiveService _archiveService;
    private readonly Serilog.ILogger _logger;

    public ArchiveController(
        IArchiveService archiveService,
        Serilog.ILogger logger)
    {
        _archiveService = archiveService;
        _logger = logger;
    }

    /// <summary>
    /// РџРѕР»СѓС‡РёС‚СЊ РІСЃРµ РєР°С‚РµРіРѕСЂРёРё РґР»СЏ СЃРµРєС†РёРё 33
    /// </summary>
    [HttpGet("categories")]
    public async Task<ActionResult<List<CategoryDto>>> GetCategories()
    {
        var correlationId = HttpContext.Items["CorrelationId"]?.ToString() ?? "unknown";
        
        try
        {
            _logger.Information("[{CorrelationId}] Getting categories for section 33", correlationId);
            
            var categories = await _archiveService.GetCategoriesAsync();
            
            _logger.Information("[{CorrelationId}] Retrieved {Count} categories", correlationId, categories.Count);
            
            return Ok(categories);
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Error("[{CorrelationId}] Archive category lookup failed; error type {ErrorType}", correlationId, ex.GetType().Name);
            return StatusCode(500, new { error = "Failed to get categories", status = 500 });
        }
    }

    /// <summary>
    /// РЎРѕР·РґР°С‚СЊ РЅРѕРІСѓСЋ РєР°С‚РµРіРѕСЂРёСЋ
    /// </summary>
    [HttpPost("categories")]
    public async Task<ActionResult<CategoryDto>> CreateCategory([FromBody] CreateCategoryRequest request)
    {
        var correlationId = HttpContext.Items["CorrelationId"]?.ToString() ?? "unknown";
        
        try
        {
            if (string.IsNullOrWhiteSpace(request.Title))
            {
                _logger.Warning("[{CorrelationId}] Create category failed: title is empty", correlationId);
                return BadRequest(new { error = "Title is required", status = 400 });
            }
            
            _logger.Information("[{CorrelationId}] Creating archive category", correlationId);
            
            var category = await _archiveService.CreateCategoryAsync(request.Title);
            
            _logger.Information("[{CorrelationId}] Category created: {Id}", correlationId, category.Id);
            
            return Created("/api/archive/categories", category);
        }
        catch (Exception ex)
        {
            _logger.Error("[{CorrelationId}] Archive category creation failed; error type {ErrorType}", correlationId, ex.GetType().Name);
            return StatusCode(500, new { error = "Failed to create category", status = 500 });
        }
    }

    /// <summary>
    /// РЈРґР°Р»РёС‚СЊ РєР°С‚РµРіРѕСЂРёСЋ Р°СЂС…РёРІР° РїРѕ ID
    /// </summary>
    [HttpDelete("categories/{categoryId}")]
    public async Task<IActionResult> DeleteCategory(int categoryId)
    {
        var correlationId = HttpContext.Items["CorrelationId"]?.ToString() ?? "unknown";
        
        try
        {
            _logger.Information("[{CorrelationId}] Deleting category: {CategoryId}", correlationId, categoryId);
            
            await _archiveService.DeleteCategoryAsync(categoryId);
            
            _logger.Information("[{CorrelationId}] Category deleted: {CategoryId}", correlationId, categoryId);
            
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.Error("[{CorrelationId}] Archive category deletion failed for {CategoryId}; error type {ErrorType}", correlationId, categoryId, ex.GetType().Name);
            return StatusCode(500, new { error = "Failed to delete category", status = 500 });
        }
    }

    /// <summary>
    /// РџРѕР»СѓС‡РёС‚СЊ СЃРїРёСЃРѕРє СЌР»РµРјРµРЅС‚РѕРІ РєРѕРЅС‚РµРЅС‚Р° РґР»СЏ РєР°С‚РµРіРѕСЂРёРё
    /// </summary>
    [HttpGet("categories/{categoryId}/items")]
    public async Task<ActionResult<List<ContentItemDto>>> GetContentItems(int categoryId)
    {
        var correlationId = HttpContext.Items["CorrelationId"]?.ToString() ?? "unknown";
        
        try
        {
            _logger.Information("[{CorrelationId}] Getting content items for category: {CategoryId}", correlationId, categoryId);
            
            var items = await _archiveService.GetContentItemsAsync(categoryId);
            
            _logger.Information("[{CorrelationId}] Retrieved {Count} content items", correlationId, items.Count);
            
            return Ok(items);
        }
        catch (Exception ex)
        {
            _logger.Error("[{CorrelationId}] Archive content lookup failed for category {CategoryId}; error type {ErrorType}", correlationId, categoryId, ex.GetType().Name);
            return StatusCode(500, new { error = "Failed to get content items", status = 500 });
        }
    }

    /// <summary>
    /// Р”РѕР±Р°РІРёС‚СЊ Р·Р°РїРёСЃСЊ Рѕ РјРµСЂРѕРїСЂРёСЏС‚РёРё РІ РєРѕРЅС‚РµРЅС‚
    /// </summary>
    [HttpPost("items")]
    public async Task<ActionResult<ContentItemDto>> AddEvent([FromBody] AddEventRequest request)
    {
        var correlationId = HttpContext.Items["CorrelationId"]?.ToString() ?? "unknown";
        
        try
        {
            if (string.IsNullOrWhiteSpace(request.EventType))
            {
                _logger.Warning("[{CorrelationId}] Add event failed: eventType is empty", correlationId);
                return BadRequest(new { error = "EventType is required", status = 400 });
            }
            
            _logger.Information("[{CorrelationId}] Adding event to archive content item {ContentId}",
                correlationId, request.ContentId);
            
            var contentItem = await _archiveService.AddEventToContentAsync(
                request.ContentId, 
                request.EventType, 
                request.Url,
                request.StartDate, 
                request.EndDate,
                request.BannerId);
            
            _logger.Information("[{CorrelationId}] Event added to content: {ContentId}", correlationId, contentItem.Id);
            
            return Ok(contentItem);
        }
        catch (Exception ex)
        {
            _logger.Error("[{CorrelationId}] Archive event addition failed for content {ContentId}; error type {ErrorType}", correlationId, request.ContentId, ex.GetType().Name);
            return StatusCode(500, new { error = "Failed to add event", status = 500 });
        }
    }

    /// <summary>
    /// РЎРѕР·РґР°С‚СЊ РЅРѕРІС‹Р№ СЌР»РµРјРµРЅС‚ РєРѕРЅС‚РµРЅС‚Р° РІ РєР°С‚РµРіРѕСЂРёРё
    /// </summary>
    [HttpPost("content-items")]
    public async Task<ActionResult<ContentItemDto>> CreateContentItem([FromBody] CreateContentItemRequest request)
    {
        var correlationId = HttpContext.Items["CorrelationId"]?.ToString() ?? "unknown";
        
        try
        {
            if (string.IsNullOrWhiteSpace(request.Title))
            {
                _logger.Warning("[{CorrelationId}] Create content item failed: title is empty", correlationId);
                return BadRequest(new { error = "Title is required", status = 400 });
            }
            
            _logger.Information("[{CorrelationId}] Creating archive content item for category {CatId}",
                correlationId, request.CatId);
            
            var item = await _archiveService.CreateContentItemAsync(request.Title, request.CatId);
            
            _logger.Information("[{CorrelationId}] Content item created: {Id}", correlationId, item.Id);
            
            return Created($"/api/archive/categories/{item.CatId}/items", item);
        }
        catch (Exception ex)
        {
            _logger.Error("[{CorrelationId}] Archive content item creation failed; error type {ErrorType}", correlationId, ex.GetType().Name);
            return StatusCode(500, new { error = "Failed to create content item", status = 500 });
        }
    }

    /// <summary>
    /// РЈРґР°Р»РёС‚СЊ СЌР»РµРјРµРЅС‚ РєРѕРЅС‚РµРЅС‚Р° РїРѕ ID
    /// </summary>
    [HttpDelete("content-items/{contentId}")]
    public async Task<IActionResult> DeleteContentItem(int contentId)
    {
        var correlationId = HttpContext.Items["CorrelationId"]?.ToString() ?? "unknown";
        
        try
        {
            _logger.Information("[{CorrelationId}] Deleting content item: {ContentId}", correlationId, contentId);
            
            await _archiveService.DeleteContentItemAsync(contentId);
            
            _logger.Information("[{CorrelationId}] Content item deleted: {ContentId}", correlationId, contentId);
            
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.Error("[{CorrelationId}] Archive content item deletion failed for {ContentId}; error type {ErrorType}", correlationId, contentId, ex.GetType().Name);
            return StatusCode(500, new { error = "Failed to delete content item", status = 500 });
        }
    }
}
