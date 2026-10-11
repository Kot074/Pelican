using Pelican.Banners.DTOs;

namespace Pelican.Banners.Services.ArchiveService;

/// <summary>
/// Сервис для работы с архивом мероприятий
/// </summary>
public interface IArchiveService
{
    /// <summary>
    /// Получить все категории для секции 33
    /// </summary>
    Task<List<CategoryDto>> GetCategoriesAsync();
    
    /// <summary>
    /// Создать новую категорию
    /// </summary>
    Task<CategoryDto> CreateCategoryAsync(string title, int sectionId = 33);
    
    /// <summary>
    /// Получить список элементов контента для категории
    /// </summary>
    Task<List<ContentItemDto>> GetContentItemsAsync(int categoryId);
    
    /// <summary>
    /// Добавить запись о мероприятии в контент
    /// </summary>
    Task<ContentItemDto> AddEventToContentAsync(int contentId, string eventType, DateTime startDate, DateTime endDate, Guid? bannerId = null);
}
