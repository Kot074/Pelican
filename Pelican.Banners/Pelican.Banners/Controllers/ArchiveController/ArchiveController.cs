using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pelican.Banners.DTOs;
using Pelican.Banners.Services.ArchiveService;
using Serilog;

namespace Pelican.Banners.Controllers.ArchiveController;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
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
    /// Получить все категории для секции 33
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
    /// Создать новую категорию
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
            
            return CreatedAtAction(nameof(GetCategories), new { category }, category);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "[{CorrelationId}] Error creating category: {Title}", correlationId, request.Title);
            return StatusCode(500, new { error = "Failed to create category", status = 500 });
        }
    }

    /// <summary>
    /// Получить список элементов контента для категории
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
    /// Добавить запись о мероприятии в контент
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
}
