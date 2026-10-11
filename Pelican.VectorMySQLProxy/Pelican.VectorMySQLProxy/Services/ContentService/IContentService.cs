using Pelican.VectorMySQLProxy.DTOs;

namespace Pelican.VectorMySQLProxy.Services.ContentService;

public interface IContentService
{
    /// <summary>
    /// Получение списка контента с фильтрацией по catid
    /// </summary>
    Task<List<ContentDto>> GetContentAsync(int? catid = null, int? state = null);

    /// <summary>
    /// Получение контента по ID
    /// </summary>
    Task<ContentDto?> GetContentByIdAsync(int id);

    /// <summary>
    /// Создание нового контента
    /// </summary>
    Task<ContentDto> CreateContentAsync(ContentCreateDto dto);

    /// <summary>
    /// Обновление контента
    /// </summary>
    Task<ContentDto?> UpdateContentAsync(int id, ContentUpdateDto dto);

    /// <summary>
    /// Удаление контента
    /// </summary>
    Task<bool> DeleteContentAsync(int id);
}
