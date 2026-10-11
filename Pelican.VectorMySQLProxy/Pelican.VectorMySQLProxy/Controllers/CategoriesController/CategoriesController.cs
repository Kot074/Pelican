using Microsoft.AspNetCore.Mvc;
using Pelican.VectorMySQLProxy.DTOs;
using Pelican.VectorMySQLProxy.Services.CategoriesService;

namespace Pelican.VectorMySQLProxy.Controllers.CategoriesController;

/// <summary>
/// Контроллер для работы с категориями (jos_categories)
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class CategoriesController(ICategoriesService categoriesService) : ControllerBase
{
    /// <summary>
    /// Получение списка категорий с фильтрацией по section
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<CategoryDto>>> GetCategories(
        [FromQuery] string? section = null)
    {
        var categories = await categoriesService.GetCategoriesAsync(section);
        return Ok(categories);
    }

    /// <summary>
    /// Получение категории по ID
    /// </summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<CategoryDto>> GetCategoryById(int id)
    {
        var category = await categoriesService.GetCategoryByIdAsync(id);
        if (category == null)
            return NotFound();

        return Ok(category);
    }

    /// <summary>
    /// Создание новой категории
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<CategoryDto>> CreateCategory([FromBody] CategoryCreateDto dto)
    {
        var category = await categoriesService.CreateCategoryAsync(dto);
        return CreatedAtAction(nameof(GetCategoryById), new { id = category.Id }, category);
    }

    /// <summary>
    /// Обновление категории
    /// </summary>
    [HttpPut("{id}")]
    public async Task<ActionResult<CategoryDto>> UpdateCategory(int id, [FromBody] CategoryUpdateDto dto)
    {
        var category = await categoriesService.UpdateCategoryAsync(id, dto);
        if (category == null)
            return NotFound();

        return Ok(category);
    }

    /// <summary>
    /// Удаление категории
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var result = await categoriesService.DeleteCategoryAsync(id);
        if (!result)
            return NotFound();

        return NoContent();
    }
}
