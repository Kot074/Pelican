using Microsoft.EntityFrameworkCore;
using Pelican.VectorMySQLProxy.Common;
using Pelican.VectorMySQLProxy.Data;
using Pelican.VectorMySQLProxy.DTOs;
using Pelican.VectorMySQLProxy.Models;
using Pelican.VectorMySQLProxy.Services.CategoriesService;
using Serilog;
using ILogger = Serilog.ILogger;

namespace Pelican.VectorMySQLProxy.Services.CategoriesService;

public class CategoriesService : ICategoriesService
{
    private readonly VectorMySQLProxyContext _context;
    private readonly ILogger _logger;

    public CategoriesService(VectorMySQLProxyContext context, ILogger logger)
    {
        _context = context;
        _logger = logger.ForContext<CategoriesService>();
    }

    public async Task<List<CategoryDto>> GetCategoriesAsync(string? section = null)
    {
        try
        {
            var query = _context.JosCategories.AsQueryable();

            if (!string.IsNullOrEmpty(section))
            {
                query = query.Where(c => c.Section == section);
            }

            var categories = await query
                .OrderBy(c => c.Ordering)
                .ThenBy(c => c.Id)
                .ToListAsync();

            return categories.Select(ToCategoryDto).ToList();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting categories");
            return new List<CategoryDto>();
        }
    }

    public async Task<CategoryDto?> GetCategoryByIdAsync(int id)
    {
        try
        {
            var category = await _context.JosCategories.FindAsync(id);
            return category == null ? null : ToCategoryDto(category);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting category by id: {Id}", id);
            return null;
        }
    }

    public async Task<CategoryDto> CreateCategoryAsync(CategoryCreateDto dto)
    {
        var category = new JosCategory
        {
            Title = dto.Title,
            Name = dto.Title,
            Alias = string.Empty,
            Image = string.Empty,
            Section = dto.Section,
            ImagePosition = "left",
            Description = string.Empty,
            Published = 1,
            Ordering = 0,
            Access = 0,
            Count = 0,
            Params = "{}"
        };

        _context.JosCategories.Add(category);
        await _context.SaveChangesAsync();

        // Генерируем alias после сохранения (когда известен ID)
        category.Alias = AliasGenerator.Generate(category.Id);
        await _context.SaveChangesAsync();

        _logger.Information("Category created: {Id} - {Title} - Section: {Section} - Alias: {Alias}",
            category.Id, category.Title, category.Section, category.Alias);
        return ToCategoryDto(category);
    }

    public async Task<CategoryDto?> UpdateCategoryAsync(int id, CategoryUpdateDto dto)
    {
        var category = await _context.JosCategories.FindAsync(id);
        if (category == null)
            return null;

        if (dto.Title != null)
        {
            category.Title = dto.Title;
            category.Name = dto.Title;
            category.Alias = AliasGenerator.Generate(category.Id);
        }
        if (dto.Section != null)
            category.Section = dto.Section;
        if (dto.Ordering.HasValue)
            category.Ordering = dto.Ordering.Value;

        await _context.SaveChangesAsync();

        _logger.Information("Category updated: {Id}", id);
        return ToCategoryDto(category);
    }

    public async Task<bool> DeleteCategoryAsync(int id)
    {
        try
        {
            var category = await _context.JosCategories.FindAsync(id);
            if (category == null)
                return false;

            _context.JosCategories.Remove(category);
            await _context.SaveChangesAsync();

            _logger.Information("Category deleted: {Id}", id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error deleting category: {Id}", id);
            return false;
        }
    }

    private static CategoryDto ToCategoryDto(JosCategory category)
    {
        return new CategoryDto(
            Id: category.Id,
            Section: category.Section,
            Title: category.Title
        );
    }
}
