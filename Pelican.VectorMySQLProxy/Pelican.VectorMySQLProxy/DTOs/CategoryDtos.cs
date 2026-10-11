namespace Pelican.VectorMySQLProxy.DTOs;

/// <summary>
/// DTO для категории
/// </summary>
public record CategoryDto(
    int Id,
    string Section,
    string Title
);

/// <summary>
/// DTO для создания категории
/// </summary>
public record CategoryCreateDto(
    string Title,
    string Section
);

/// <summary>
/// DTO для обновления категории
/// </summary>
public record CategoryUpdateDto(
    string? Title = null,
    string? Section = null,
    int? Ordering = null
);
