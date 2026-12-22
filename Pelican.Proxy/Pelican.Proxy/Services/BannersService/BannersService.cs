using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.Common;
using Pelican.Proxy.Data;
using Pelican.Proxy.DTOs;
using Pelican.Proxy.Models;
using Serilog;
using ILogger = Serilog.ILogger;

namespace Pelican.Proxy.Services.BannersService;

/// <summary>
/// Реализация сервиса для работы с афишами из jos_modules
/// </summary>
public class BannersService : IBannersService
{
    private readonly ProxyDbContext _context;
    private readonly ILogger _logger;

    public BannersService(ProxyDbContext context, ILogger logger)
    {
        _context = context;
        _logger = logger.ForContext<BannersService>();
    }

    public async Task<List<BannerDto>> GetBannersAsync(int side)
    {
        try
        {
            // ID модуля: 80 = left, 74 = right
            var moduleId = side == 80 ? 80 : 74;
            
            var module = await _context.JosModules
                .FirstOrDefaultAsync(m => m.Id == moduleId);

            if (module == null)
            {
                _logger.Warning("Module not found for side: {Side} (moduleId: {ModuleId})", side, moduleId);
                return new List<BannerDto>();
            }

            var banners = BannerHtmlParser.ParseBanners(module.Content);

            var result = banners.Select(b =>
            {
                var (startDate, endDate) = DateParser.Parse(b.DateText);
                
                return new BannerDto(
                    Id: b.Id,
                    Side: side,
                    Url: b.Url,
                    Color: b.Color,
                    Type: b.Type,
                    Title: b.Title,
                    StartDate: startDate,
                    EndDate: endDate,
                    IsVisible: b.IsVisible,
                    Schedule: b.Schedule
                );
            })
            // Сортировка: сначала по StartDate (убывание), затем по EndDate (убывание)
            // null-значения в конце списка
            .OrderByDescending(b => b.StartDate.HasValue)
            .ThenByDescending(b => b.StartDate)
            .ThenByDescending(b => b.EndDate.HasValue)
            .ThenByDescending(b => b.EndDate)
            .ToList();

            _logger.Information("Retrieved {Count} banners for side: {Side}", result.Count, side);
            return result;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting banners for side: {Side}", side);
            return new List<BannerDto>();
        }
    }

    public async Task<BannerDto?> GetBannerByIdAsync(Guid id)
    {
        try
        {
            // Ищем в обоих модулях
            foreach (var moduleId in new[] { 80, 74 })
            {
                var side = moduleId;
                var module = await _context.JosModules
                    .FirstOrDefaultAsync(m => m.Id == moduleId);

                if (module == null) continue;

                var banners = BannerHtmlParser.ParseBanners(module.Content);
                var banner = banners.FirstOrDefault(b => b.Id == id);

                if (banner != null)
                {
                    var (startDate, endDate) = DateParser.Parse(banner.DateText);
                    return new BannerDto(
                        Id: id,
                        Side: side,
                        Url: banner.Url,
                        Color: banner.Color,
                        Type: banner.Type,
                        Title: banner.Title,
                        StartDate: startDate,
                        EndDate: endDate,
                        IsVisible: banner.IsVisible,
                        Schedule: banner.Schedule
                    );
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting banner by id: {Id}", id);
            return null;
        }
    }

    public async Task<BannerDto> CreateBannerAsync(BannerCreateDto dto)
    {
        try
        {
            var moduleId = dto.Side == 80 ? 80 : 74;
            var module = await _context.JosModules.FindAsync(moduleId);
            if (module == null)
                throw new InvalidOperationException($"Module not found with id {moduleId}");

            var bannerId = Guid.NewGuid();
            var dateText = DateParser.Format(dto.StartDate, dto.EndDate);
            
            // Вставляем афишу с сортировкой по дате (новый подход: парсим -> добавляем -> сортируем -> генерируем)
            var newContent = BannerHtmlParser.InsertBannerInOrder(
                module.Content, 
                bannerId, 
                dto.Url, 
                dto.Color, 
                dto.Type, 
                dto.Title, 
                dateText,
                dto.StartDate,
                dto.IsVisible
            );

            module.Content = newContent;
            await _context.SaveChangesAsync();

            _logger.Information("Banner created: {Id} for module: {ModuleId}, side: {Side}",
                bannerId, moduleId, dto.Side);

            return new BannerDto(
                Id: bannerId,
                Side: dto.Side,
                Url: dto.Url,
                Color: dto.Color,
                Type: dto.Type,
                Title: dto.Title,
                StartDate: dto.StartDate,
                EndDate: dto.EndDate,
                IsVisible: dto.IsVisible
            );
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error creating banner");
            throw;
        }
    }

    public async Task<BannerDto?> UpdateBannerAsync(Guid id, BannerUpdateDto dto)
    {
        try
        {
            // Находим афишу в обоих модулях
            foreach (var moduleId in new[] { 80, 74 })
            {
                var side = moduleId;
                var module = await _context.JosModules.FindAsync(moduleId);
                if (module == null) continue;

                var banners = BannerHtmlParser.ParseBanners(module.Content);
                var banner = banners.FirstOrDefault(b => b.Id == id);

                if (banner == null) continue;

                var (currentStart, currentEnd) = DateParser.Parse(banner.DateText);
                
                var newUrl = dto.Url ?? banner.Url;
                var newColor = dto.Color ?? banner.Color;
                var newType = dto.Type ?? banner.Type;
                var newTitle = dto.Title ?? banner.Title;
                var targetSide = dto.Side is 74 or 80 ? dto.Side.Value : side;
                var newStartDate = dto.StartDate ?? currentStart;
                if (targetSide != side)
                    newStartDate ??= DateTime.UtcNow;
                var newEndDate = dto.EndDate ?? currentEnd;
                if (currentStart == currentEnd && newEndDate == currentEnd)
                    newEndDate = newStartDate;

                var dateText = DateParser.Format(newStartDate, newEndDate);

                var isVisible = dto.IsVisible ?? banner.IsVisible;
                var schedule = dto.Schedule ?? banner.Schedule;
                if (targetSide == side)
                {
                    if (dto is { Url: null, Color: null, Type: null, Title: null, StartDate: null, EndDate: null, Side: null }
                        && (dto.IsVisible.HasValue || dto.Schedule is not null))
                    {
                        module.Content = module.Content.Replace(banner.HtmlBlock,
                            BannerHtmlParser.ChangePublication(banner, isVisible, schedule), StringComparison.Ordinal);
                    }
                    else
                    {
                        module.Content = BannerHtmlParser.UpdateBannerInHtml(
                            module.Content, id, newUrl, newColor, newType, newTitle, dateText, isVisible, schedule);
                    }
                }
                else
                {
                    var target = await _context.JosModules.FindAsync(targetSide);
                    if (target == null)
                        throw new InvalidOperationException($"Module not found with id {targetSide}");

                    var targetContent = BannerHtmlParser.InsertBannerInOrder(
                        target.Content, id, newUrl, newColor, newType, newTitle, dateText, newStartDate, isVisible, schedule);
                    module.Content = BannerHtmlParser.RemoveBannerFromHtml(module.Content, id);
                    target.Content = targetContent;
                }
                await _context.SaveChangesAsync();

                _logger.Information("Banner updated: {Id} for module: {ModuleId}", id, targetSide);

                return new BannerDto(
                    Id: id,
                    Side: targetSide,
                    Url: newUrl,
                    Color: newColor,
                    Type: newType,
                    Title: newTitle,
                    StartDate: newStartDate,
                    EndDate: newEndDate,
                    IsVisible: isVisible,
                    Schedule: schedule is { ShowOn: null, HideOn: null } ? null : schedule
                );
            }

            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error updating banner with id: {Id}", id);
            return null;
        }
    }

    public async Task<bool> DeleteBannerAsync(Guid id)
    {
        try
        {
            // Находим афишу в обоих модулях
            foreach (var moduleId in new[] { 80, 74 })
            {
                var side = moduleId;
                var module = await _context.JosModules.FindAsync(moduleId);
                if (module == null) continue;

                var banners = BannerHtmlParser.ParseBanners(module.Content);
                var banner = banners.FirstOrDefault(b => b.Id == id);

                if (banner == null) continue;

                // Удаляем баннер по ID (новый подход: парсим -> фильтруем по ID -> генерируем HTML)
                var newContent = BannerHtmlParser.RemoveBannerFromHtml(module.Content, id);
                module.Content = newContent;
                await _context.SaveChangesAsync();

                _logger.Information("Banner deleted: {Id} from module: {ModuleId}", id, moduleId);
                return true;
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error deleting banner with id: {Id}", id);
            return false;
        }
    }

    public async Task<int> MigrateBannersAsync()
    {
        int migratedCount = 0;
        var moduleIds = new[] { 80, 74 }; // Левая и правая стороны

        foreach (var moduleId in moduleIds)
        {
            var module = await _context.JosModules.FindAsync(moduleId);
            if (module == null)
            {
                _logger.Warning("Module {ModuleId} not found for migration", moduleId);
                continue;
            }

            // Проверяем, есть ли уже GUID
            if (module.Content.Contains("<!-- banner_id:"))
            {
                _logger.Information("Module {ModuleId} already has GUIDs, skipping", moduleId);
                continue;
            }

            _logger.Information("Migrating module {ModuleId}...", moduleId);
            
            var banners = BannerHtmlParser.ParseBanners(module.Content);
            _logger.Information("  Found {Count} banners in module {ModuleId}", banners.Count, moduleId);

            if (!banners.Any())
                continue;

            // Перегенерируем HTML с GUID для каждой афиши
            string newContent = module.Content;
            
            foreach (var banner in banners)
            {
                var newGuid = Guid.NewGuid();
                var (start, end) = DateParser.Parse(banner.DateText);
                var dateText = DateParser.Format(start, end);
                
                if (!banner.IsVisible || banner.Schedule is not null)
                    continue;

                var newHtml = BannerHtmlParser.GenerateBannerHtml(
                    newGuid,
                    banner.Url,
                    banner.Color,
                    banner.Type,
                    banner.Title,
                    dateText
                );
                
                // Заменяем старый HTML-блок на новый с GUID
                newContent = newContent.Replace(banner.HtmlBlock, newHtml);
            }

            // Сохраняем только если изменилось
            if (newContent != module.Content)
            {
                module.Content = newContent;
                await _context.SaveChangesAsync();
                migratedCount += banners.Count;
                _logger.Information("✓ Migrated {Count} banners in module {ModuleId}", banners.Count, moduleId);
            }
        }

        _logger.Information("Migration completed! Total migrated: {Count}", migratedCount);
        return migratedCount;
    }
}
