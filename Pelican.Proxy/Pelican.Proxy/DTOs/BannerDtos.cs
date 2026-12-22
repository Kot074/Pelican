namespace Pelican.Proxy.DTOs;

/// <summary>
/// DTO для афиши (ответ)
/// </summary>
public record BannerDto(
    Guid Id,              // Уникальный идентификатор афиши (GUID)
    int Side,             // 80 = левая сторона, 74 = правая сторона
    string Url,
    string Color,
    string Type,
    string Title,
    DateTime? StartDate,  // Дата начала (nullable)
    DateTime? EndDate,
    bool IsVisible = true,
    BannerScheduleDto? Schedule = null
);

/// <summary>
/// DTO для создания афиши
/// </summary>
public record BannerCreateDto(
    int Side,             // Сторона афиши (80 или 74)
    string Url,
    string Color,
    string Type,
    string Title,
    DateTime StartDate,   // Дата начала (обязательно)
    DateTime? EndDate,    // Дата окончания (опционально, если null то одиночная дата)
    bool IsVisible = true
);

/// <summary>
/// DTO для обновления афиши
/// </summary>
public record BannerUpdateDto(
    string? Url = null,
    string? Color = null,
    string? Type = null,
    string? Title = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int? Side = null,
    bool? IsVisible = null,
    BannerScheduleDto? Schedule = null
);

public record BannerScheduleDto(DateOnly? ShowOn, DateOnly? HideOn);
