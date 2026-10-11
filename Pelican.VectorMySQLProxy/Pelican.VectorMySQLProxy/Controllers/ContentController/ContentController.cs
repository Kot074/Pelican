using Microsoft.AspNetCore.Mvc;
using Pelican.VectorMySQLProxy.DTOs;
using Pelican.VectorMySQLProxy.Services.ContentService;

namespace Pelican.VectorMySQLProxy.Controllers.ContentController;

/// <summary>
/// Контроллер для работы с контентом (jos_content)
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ContentController(IContentService contentService) : ControllerBase
{
    /// <summary>
    /// Получение списка контента с фильтрацией
    /// </summary>
    /// <param name="catid">ID категории (опционально)</param>
    /// <param name="state">Статус: 1=опубликован, 0=не опубликован, -1=в корзине (опционально)</param>
    [HttpGet]
    public async Task<ActionResult<List<ContentDto>>> GetContent(
        [FromQuery] int? catid = null,
        [FromQuery] int? state = null)
    {
        var contents = await contentService.GetContentAsync(catid, state);
        return Ok(contents);
    }

    /// <summary>
    /// Получение контента по ID
    /// </summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<ContentDto>> GetContentById(int id)
    {
        var content = await contentService.GetContentByIdAsync(id);
        if (content == null)
            return NotFound();

        return Ok(content);
    }

    /// <summary>
    /// Создание нового контента
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ContentDto>> CreateContent([FromBody] ContentCreateDto dto)
    {
        var content = await contentService.CreateContentAsync(dto);
        return CreatedAtAction(nameof(GetContentById), new { id = content.Id }, content);
    }

    /// <summary>
    /// Обновление контента
    /// </summary>
    [HttpPut("{id}")]
    public async Task<ActionResult<ContentDto>> UpdateContent(int id, [FromBody] ContentUpdateDto dto)
    {
        var content = await contentService.UpdateContentAsync(id, dto);
        if (content == null)
            return NotFound();

        return Ok(content);
    }

    /// <summary>
    /// Удаление контента
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteContent(int id)
    {
        var result = await contentService.DeleteContentAsync(id);
        if (!result)
            return NotFound();

        return NoContent();
    }
}
