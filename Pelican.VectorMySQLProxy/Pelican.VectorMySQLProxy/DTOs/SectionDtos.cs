namespace Pelican.VectorMySQLProxy.DTOs;

/// <summary>
/// DTO для раздела
/// </summary>
public record SectionDto(
    int Id,
    string Title
);

/// <summary>
/// DTO для создания/обновления раздела
/// </summary>
public record SectionCreateDto(
    string Title
);

/// <summary>
/// DTO для обновления раздела
/// </summary>
public record SectionUpdateDto(
    string? Title = null,
    string? Alias = null,
    int? Published = null,
    int? Ordering = null
);
