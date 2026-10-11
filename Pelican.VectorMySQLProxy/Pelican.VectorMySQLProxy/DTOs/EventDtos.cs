namespace Pelican.VectorMySQLProxy.DTOs;

/// <summary>
/// DTO для мероприятия
/// </summary>
public record EventDto(
    int SectionId,
    int CategoryId,
    List<EventContentItemDto> ContentItems
);

/// <summary>
/// Запись контента в мероприятии
/// </summary>
public record EventContentItemDto(
    int Id,
    string Title,
    string FileUrl
);

/// <summary>
/// DTO для создания мероприятия
/// </summary>
public record EventCreateDto(
    string Title,
    int SectionId,
    List<EventContentItemCreateDto> ContentItems = null!);

/// <summary>
/// Элемент контента при создании
/// </summary>
public record EventContentItemCreateDto(
    string Title,
    string? FileUrl = null
);

/// <summary>
/// DTO для обновления мероприятия
/// </summary>
public record EventUpdateDto(
    int? SectionId = null,
    List<EventContentItemUpdateDto>? ContentItems = null
);

/// <summary>
/// Элемент контента при обновлении
/// </summary>
public record EventContentItemUpdateDto(
    int Id,
    string? Title = null,
    string? FileUrl = null
);
