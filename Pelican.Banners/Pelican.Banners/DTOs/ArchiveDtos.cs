namespace Pelican.Banners.DTOs;

/// <summary>
/// DTO для категории
/// </summary>
public record CategoryDto(
    int Id,
    string Title,
    string Section
);

/// <summary>
/// DTO для создания категории
/// </summary>
public record CreateCategoryRequest(
    string Title
);

/// <summary>
/// DTO для элемента контента
/// </summary>
public record ContentItemDto(
    int Id,
    string Title,
    string IntroText,
    int CatId
);

/// <summary>
/// DTO для добавления события в контент
/// </summary>
public record AddEventRequest(
    int ContentId,
    string EventType,
    DateTime StartDate,
    DateTime EndDate,
    Guid? BannerId = null
);
