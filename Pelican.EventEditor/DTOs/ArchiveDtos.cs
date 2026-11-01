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
    string Url,
    string StartDate,
    string EndDate,
    Guid? BannerId = null
);

/// <summary>
/// DTO для создания элемента контента
/// </summary>
public record CreateContentItemRequest(
    string Title,
    int CatId
);
