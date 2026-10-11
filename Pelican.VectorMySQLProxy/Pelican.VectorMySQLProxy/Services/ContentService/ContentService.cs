using Microsoft.EntityFrameworkCore;
using Pelican.VectorMySQLProxy.Common;
using Pelican.VectorMySQLProxy.Data;
using Pelican.VectorMySQLProxy.DTOs;
using Pelican.VectorMySQLProxy.Models;
using Serilog;
using ILogger = Serilog.ILogger;

namespace Pelican.VectorMySQLProxy.Services.ContentService;

public class ContentService : IContentService
{
    private readonly VectorMySQLProxyContext _context;
    private readonly ILogger _logger;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ContentService(
        VectorMySQLProxyContext context, 
        ILogger logger,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _logger = logger.ForContext<ContentService>();
        _httpContextAccessor = httpContextAccessor;
    }

    private int? GetUserIdFromContext()
    {
        // TODO: Извлекать из JWT токена
        // Сейчас захардкожено 62 для тестирования
        return 62;
    }

    private async Task<int> GetSectionIdByCategoryAsync(int catId)
    {
        try
        {
            // Загружаем категорию и получаем имя раздела
            var category = await _context.JosCategories.FindAsync(catId);
            if (category != null && !string.IsNullOrEmpty(category.Section))
            {
                // Ищем раздел по имени (section в категории хранит имя/ID раздела)
                var section = await _context.JosSections
                    .FirstOrDefaultAsync(s => s.Name == category.Section || s.Id.ToString() == category.Section);
                
                if (section != null)
                {
                    return section.Id;
                }
            }
            
            // Fallback: ищем первый раздел с event_editor
            var firstSection = await _context.JosSections
                .FirstOrDefaultAsync(s => s.Description != null && s.Description.Contains("event_editor"));
            return firstSection?.Id ?? 0;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error getting section id for category {CatId}", catId);
            return 0;
        }
    }

    public async Task<List<ContentDto>> GetContentAsync(int? catid = null, int? state = null)
    {
        try
        {
            var query = _context.JosContents.AsQueryable();

            if (catid.HasValue)
            {
                query = query.Where(c => c.CatId == catid.Value);
            }

            if (state.HasValue)
            {
                query = query.Where(c => c.State == state.Value);
            }
            else
            {
                // По умолчанию возвращаем только опубликованные записи
                query = query.Where(c => c.State == 1);
            }

            // Сортировка по ordering, затем по id
            query = query.OrderBy(c => c.Ordering).ThenBy(c => c.Id);

            var contents = await query.ToListAsync();

            return contents.Select(ToContentDto).ToList();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting content");
            return new List<ContentDto>();
        }
    }

    public async Task<ContentDto?> GetContentByIdAsync(int id)
    {
        try
        {
            var content = await _context.JosContents.FindAsync(id);
            return content == null ? null : ToContentDto(content);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting content by id: {Id}", id);
            return null;
        }
    }

    public async Task<ContentDto> CreateContentAsync(ContentCreateDto dto)
    {
        var now = DateTime.Now;
        var userId = GetUserIdFromContext() ?? 0;
        var sectionId = await GetSectionIdByCategoryAsync(dto.Catid);
        
        var content = new JosContent
        {
            Title = dto.Title,
            Alias = string.Empty,
            TitleAlias = string.Empty,
            Introtext = dto.IntroText,
            Fulltext = string.Empty,
            State = 1,
            SectionId = sectionId,
            Mask = 0,
            CatId = dto.Catid,
            Created = now,
            CreatedBy = userId,
            CreatedByAlias = string.Empty,
            Modified = now,
            ModifiedBy = userId,
            CheckedOut = 0,
            CheckedOutTime = new DateTime(0001, 1, 1),
            PublishUp = now, // Дата создания контента (с временем)
            PublishDown = DateTime.MaxValue, // Без ограничения по времени
            Images = string.Empty,
            Urls = string.Empty,
            Attribs = string.Empty,
            Version = 1,
            ParentId = 0,
            Ordering = -1,
            MetaKey = string.Empty,
            MetaDesc = string.Empty,
            Access = 0, // Публичный доступ
            Hits = 0,
            Metadata = string.Empty
        };

        _context.JosContents.Add(content);
        await _context.SaveChangesAsync();

        // Генерируем алиас после сохранения (когда известен ID)
        content.Alias = AliasGenerator.Generate(content.Id);
        await _context.SaveChangesAsync();

        // Добавляем на главную, если требуется
        if (dto.ShowOnFrontpage)
        {
            var frontpage = new JosContentFrontpage
            {
                ContentId = content.Id,
                Ordering = 0
            };
            _context.JosContentFrontpages.Add(frontpage);
            await _context.SaveChangesAsync();
        }

        _logger.Information("Content created: {Id} - {Title} - Alias: {Alias}", 
            content.Id, content.Title, content.Alias);
        return ToContentDto(content);
    }

    public async Task<ContentDto?> UpdateContentAsync(int id, ContentUpdateDto dto)
    {
        var content = await _context.JosContents.FindAsync(id);
        if (content == null)
            return null;

        var userId = GetUserIdFromContext() ?? content.ModifiedBy;

        if (dto.Title != null)
        {
            content.Title = dto.Title;
            content.Alias = AliasGenerator.Generate(content.Id);
        }
        if (dto.IntroText != null) content.Introtext = dto.IntroText;
        if (dto.Catid.HasValue)
        {
            content.CatId = dto.Catid.Value;
            // Обновляем SectionId при изменении категории
            content.SectionId = await GetSectionIdByCategoryAsync(dto.Catid.Value);
        }
        if (dto.Ordering.HasValue) content.Ordering = dto.Ordering.Value;

        // Обновляем метаданные
        content.Modified = DateTime.Now;
        content.ModifiedBy = userId;

        // Обрабатываем флаг отображения на главной
        if (dto.ShowOnFrontpage.HasValue)
        {
            var existingFrontpage = await _context.JosContentFrontpages
                .FirstOrDefaultAsync(f => f.ContentId == id);

            if (dto.ShowOnFrontpage.Value && existingFrontpage == null)
            {
                // Добавляем на главную
                var frontpage = new JosContentFrontpage
                {
                    ContentId = id,
                    Ordering = 0
                };
                _context.JosContentFrontpages.Add(frontpage);
            }
            else if (!dto.ShowOnFrontpage.Value && existingFrontpage != null)
            {
                // Удаляем с главной
                _context.JosContentFrontpages.Remove(existingFrontpage);
            }
        }

        await _context.SaveChangesAsync();

        _logger.Information("Content updated: {Id}", id);
        return ToContentDto(content);
    }

    public async Task<bool> DeleteContentAsync(int id)
    {
        try
        {
            var content = await _context.JosContents.FindAsync(id);
            if (content == null)
                return false;

            _context.JosContents.Remove(content);
            await _context.SaveChangesAsync();

            _logger.Information("Content deleted: {Id}", id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error deleting content: {Id}", id);
            return false;
        }
    }

    private static ContentDto ToContentDto(JosContent content)
    {
        return new ContentDto(
            Id: content.Id,
            Title: content.Title,
            IntroText: content.Introtext,
            Catid: content.CatId,
            Ordering: content.Ordering
        );
    }
}
