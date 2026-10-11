namespace Pelican.VectorMySQLProxy.DTOs;

/// <summary>
/// DTO для контента (ответ)
/// </summary>
public record ContentDto(
    int Id,
    string Title,
    string IntroText,
    int Catid,
    int Ordering
);

/// <summary>
/// DTO для создания контента
/// </summary>
public record ContentCreateDto(
    string Title,
    string IntroText,
    int Catid,
    bool ShowOnFrontpage = false
);

/// <summary>
/// DTO для обновления контента
/// </summary>
public record ContentUpdateDto(
    string? Title = null,
    string? IntroText = null,
    int? Catid = null,
    int? Ordering = null,
    bool? ShowOnFrontpage = null
);
