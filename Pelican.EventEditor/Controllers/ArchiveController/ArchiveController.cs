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
        catch (Exception ex)
        {
            _logger.Error(ex, "[{CorrelationId}] Error getting categories for section 33", correlationId);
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
            
            _logger.Information("[{CorrelationId}] Creating category: {Title}", correlationId, request.Title);
            
            var category = await _archiveService.CreateCategoryAsync(request.Title);
            
            _logger.Information("[{CorrelationId}] Category created: {Id}", correlationId, category.Id);
            
            return Created("/api/archive/categories", category);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "[{CorrelationId}] Error creating category: {Title}", correlationId, request.Title);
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
            _logger.Error(ex, "[{CorrelationId}] Error deleting category: {CategoryId}", correlationId, categoryId);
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
            _logger.Error(ex, "[{CorrelationId}] Error getting content items for category: {CategoryId}", correlationId, categoryId);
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
            
            _logger.Information("[{CorrelationId}] Adding event to content: {ContentId}, Type: {EventType}", 
                correlationId, request.ContentId, request.EventType);
            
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
            _logger.Error(ex, "[{CorrelationId}] Error adding event to content: {ContentId}", correlationId, request.ContentId);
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
            
            _logger.Information("[{CorrelationId}] Creating content item: {Title} for category: {CatId}", 
                correlationId, request.Title, request.CatId);
            
            var item = await _archiveService.CreateContentItemAsync(request.Title, request.CatId);
            
            _logger.Information("[{CorrelationId}] Content item created: {Id}", correlationId, item.Id);
            
            return Created($"/api/archive/categories/{item.CatId}/items", item);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "[{CorrelationId}] Error creating content item: {Title}", correlationId, request.Title);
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
            _logger.Error(ex, "[{CorrelationId}] Error deleting content item: {ContentId}", correlationId, contentId);
            return StatusCode(500, new { error = "Failed to delete content item", status = 500 });
        }
    }
}
