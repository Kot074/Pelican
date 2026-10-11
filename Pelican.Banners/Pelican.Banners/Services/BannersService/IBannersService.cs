using Microsoft.Extensions.Logging;
using Pelican.Banners.DTOs;

namespace Pelican.Banners.Services.BannersService;

/// <summary>
/// Сервис для работы с афишами через VectorMySQLProxy
/// </summary>
public interface IBannersService
{
    /// <summary>
    /// Получить список афиш для указанной стороны
    /// </summary>
    Task<List<BannerDto>> GetBannersAsync(int side);

    /// <summary>
    /// Получить афишу по ID
    /// </summary>
    Task<BannerDto?> GetBannerByIdAsync(Guid id);

    /// <summary>
    /// Создать новую афишу
    /// </summary>
    Task<BannerDto> CreateBannerAsync(BannerCreateDto dto);

    /// <summary>
    /// Обновить афишу
    /// </summary>
    Task<BannerDto?> UpdateBannerAsync(Guid id, BannerUpdateDto dto);

    /// <summary>
    /// Обновить афишу с обработкой смены стороны
    /// </summary>
    Task<BannerDto?> UpdateBannerWithSideCheckAsync(Guid id, BannerUpdateDto dto);

    /// <summary>
    /// Удалить афишу
    /// </summary>
    Task<bool> DeleteBannerAsync(Guid id);

    /// <summary>
    /// Миграция существующих афиш — добавление GUID в HTML
    /// </summary>
    Task<int> MigrateBannersAsync();
}
