using Microsoft.AspNetCore.Mvc;
using Pelican.VectorMySQLProxy.DTOs;
using Pelican.VectorMySQLProxy.Services.SectionsService;

namespace Pelican.VectorMySQLProxy.Controllers.SectionsController;

/// <summary>
/// Контроллер для работы с разделами (jos_sections)
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class SectionsController(ISectionsService sectionsService) : ControllerBase
{
    /// <summary>
    /// Получение списка всех разделов
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<SectionDto>>> GetSections()
    {
        var sections = await sectionsService.GetSectionsAsync();
        return Ok(sections);
    }

    /// <summary>
    /// Получение раздела по ID
    /// </summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<SectionDto>> GetSectionById(int id)
    {
        var section = await sectionsService.GetSectionByIdAsync(id);
        if (section == null)
            return NotFound();

        return Ok(section);
    }

    /// <summary>
    /// Создание нового раздела
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<SectionDto>> CreateSection([FromBody] SectionCreateDto dto)
    {
        var section = await sectionsService.CreateSectionAsync(dto);
        return CreatedAtAction(nameof(GetSectionById), new { id = section.Id }, section);
    }

    /// <summary>
    /// Обновление раздела
    /// </summary>
    [HttpPut("{id}")]
    public async Task<ActionResult<SectionDto>> UpdateSection(int id, [FromBody] SectionUpdateDto dto)
    {
        var section = await sectionsService.UpdateSectionAsync(id, dto);
        if (section == null)
            return NotFound();

        return Ok(section);
    }

    /// <summary>
    /// Удаление раздела
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteSection(int id)
    {
        var result = await sectionsService.DeleteSectionAsync(id);
        if (!result)
            return NotFound();

        return NoContent();
    }
}
