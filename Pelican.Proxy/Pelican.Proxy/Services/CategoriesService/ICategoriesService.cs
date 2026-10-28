using Pelican.Proxy.DTOs;

namespace Pelican.Proxy.Services.CategoriesService;

public interface ICategoriesService
{
    Task<List<CategoryDto>> GetCategoriesAsync(string? section = null);
    Task<CategoryDto?> GetCategoryByIdAsync(int id);
    Task<CategoryDto> CreateCategoryAsync(CategoryCreateDto dto);
    Task<CategoryDto?> UpdateCategoryAsync(int id, CategoryUpdateDto dto);
    Task<bool> DeleteCategoryAsync(int id);
}
