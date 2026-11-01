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
    /// Удалить категорию по ID
    /// </summary>
    Task DeleteCategoryAsync(int categoryId);
    
    /// <summary>
    /// Получить список элементов контента для категории
    /// </summary>
    Task<List<ContentItemDto>> GetContentItemsAsync(int categoryId);
    
    /// <summary>
    /// Добавить запись о мероприятии в контент
    /// </summary>
    Task<ContentItemDto> AddEventToContentAsync(int contentId, string eventType, string url, string startDate, string endDate, Guid? bannerId = null);
    
    /// <summary>
    /// Создать новый элемент контента в категории
    /// </summary>
    Task<ContentItemDto> CreateContentItemAsync(string title, int catId);
    
    /// <summary>
    /// Удалить элемент контента по ID
    /// </summary>
    Task DeleteContentItemAsync(int contentId);
}
