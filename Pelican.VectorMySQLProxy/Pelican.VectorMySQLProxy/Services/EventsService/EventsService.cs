using Microsoft.EntityFrameworkCore;
using Pelican.VectorMySQLProxy.Common;
using Pelican.VectorMySQLProxy.Data;
using Pelican.VectorMySQLProxy.DTOs;
using Pelican.VectorMySQLProxy.Models;
using Serilog;
using ILogger = Serilog.ILogger;

namespace Pelican.VectorMySQLProxy.Services.EventsService;

/// <summary>
/// Реализация сервиса для работы с мероприятиями
/// </summary>
public class EventsService : IEventsService
{
    private readonly VectorMySQLProxyContext _context;
    private readonly ILogger _logger;

    public EventsService(VectorMySQLProxyContext context, ILogger logger)
    {
        _context = context;
        _logger = logger.ForContext<EventsService>();
    }

    public async Task<List<EventDto>> GetEventsAsync()
    {
        try
        {
            var eventSections = await _context.JosSections
                .Where(s => s.Description.Contains("event_editor") && s.Published == 1)
                .ToListAsync();

            if (!eventSections.Any())
                return new List<EventDto>();

            var sectionIds = eventSections.Select(s => s.Id).Select(Id => Id.ToString()).ToList();

            // Получаем ВСЕ категории и фильтруем в памяти (избегаем SQL-трансляции Contains(List<string>))
            var allCategories = await _context.JosCategories.ToListAsync();
            var categories = allCategories.Where(c => sectionIds.Contains(c.Section)).ToList();

            if (!categories.Any())
                return new List<EventDto>();

            var categoryIds = categories.Select(c => c.Id).ToList();

            // Batch-загружаем все content items для найденных категорий (без N+1)
            var allContent = await _context.JosContents
                .Where(c => categoryIds.Contains(c.CatId))
                .OrderBy(c => c.CatId)
                .OrderByDescending(c => c.PublishUp)
                .ToListAsync();

            // Группируем в памяти
            var groupedContent = allContent.GroupBy(c => c.CatId)
                .ToDictionary(g => g.Key, g => g.ToList());

            // Формируем результат: ВСЕ категории, даже без content items, отсортированные по ID (новые первыми)
            return categories.OrderByDescending(c => c.Id)
                .Select(cat =>
            {
                var items = groupedContent.TryGetValue(cat.Id, out var found) ? found : new List<JosContent>();
                return new EventDto(
                    SectionId: int.TryParse(cat.Section, out var sectionId) ? sectionId : 0,
                    CategoryId: cat.Id,
                    ContentItems: items
                        .Select(c => new EventContentItemDto(
                            Id: c.Id,
                            Title: c.Title,
                            FileUrl: EventHtmlParser.ExtractFileUrl(c.Introtext) ?? string.Empty
                        ))
                        .ToList()
                );
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting events");
            return new List<EventDto>();
        }
    }

    public async Task<EventDto?> GetEventByIdAsync(int categoryId)
    {
        try
        {
            var eventSections = await _context.JosSections
                .Where(s => s.Description.Contains("event_editor") && s.Published == 1)
                .ToListAsync();

            if (!eventSections.Any())
                return null;

            var sectionIds = eventSections.Select(s => s.Id).Select(Id => Id.ToString()).ToList();

            // Фильтруем в памяти (Contains(List<string>) не переводится в SQL для MySQL)
            var allCategories = await _context.JosCategories.ToListAsync();
            var category = allCategories.FirstOrDefault(c => c.Id == categoryId && sectionIds.Contains(c.Section));

            if (category == null)
                return null;

            // Получаем все ContentItems для этой категории
            var contentItems = await _context.JosContents
                .Where(c => c.CatId == categoryId)
                .OrderByDescending(c => c.PublishUp)
                .ToListAsync();

            var contentDtos = contentItems.Select(c => new EventContentItemDto(
                Id: c.Id,
                Title: c.Title,
                FileUrl: EventHtmlParser.ExtractFileUrl(c.Introtext) ?? string.Empty
            )).ToList();

            var sectionId = int.TryParse(category.Section, out var sid) ? sid : 0;

            return new EventDto(
                SectionId: sectionId,
                CategoryId: category.Id,
                ContentItems: contentDtos
            );
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting event by id: {Id}", categoryId);
            return null;
        }
    }

    public async Task<EventDto> CreateEventAsync(EventCreateDto dto)
    {
        // Валидация Title
        if (string.IsNullOrWhiteSpace(dto.Title))
        {
            throw new ArgumentException("Title мероприятия не может быть пустым");
        }

        // Создаём новую категорию с Title мероприятия
        var newCategory = new JosCategory
        {
            Title = dto.Title,
            Name = dto.Title,
            Alias = dto.Title.ToLower().Replace(" ", "-").Replace("ё", "e"),
            Image = string.Empty,
            Section = dto.SectionId.ToString(),
            ImagePosition = string.Empty,
            Description = string.Empty,
            Published = 1,
            Ordering = 0,
            Access = 0,
            Count = 0,
            Params = string.Empty
        };

        _context.JosCategories.Add(newCategory);
        await _context.SaveChangesAsync();

        int categoryId = newCategory.Id;
        _logger.Information("Created new category: {CategoryId} - Title: {Title}", categoryId, dto.Title);

        // Создаем элементы контента для категории
        if (dto.ContentItems != null)
        {
            foreach (var (itemDto, index) in dto.ContentItems.Select((value, i) => (value, i)))
            {
                var item = new JosContent
                {
                    Title = itemDto.Title,
                    Alias = string.Empty,
                    TitleAlias = string.Empty,
                    Introtext = itemDto.FileUrl != null ? EventHtmlParser.WrapFileUrlInHtml(itemDto.FileUrl) : string.Empty,
                    Fulltext = string.Empty,
                    State = 1,
                    SectionId = dto.SectionId,
                    Mask = 0,
                    CatId = categoryId,
                    Created = DateTime.Now,
                    CreatedBy = 62,
                    CreatedByAlias = string.Empty,
                    Modified = DateTime.Now,
                    ModifiedBy = 62,
                    CheckedOut = 0,
                    CheckedOutTime = DateTime.MinValue,
                    PublishUp = DateTime.Now,
                    PublishDown = DateTime.MaxValue,
                    Images = string.Empty,
                    Urls = string.Empty,
                    Attribs = "show_title=\nlink_titles=\nshow_intro=\nshow_section=\nlink_section=\nshow_category=\nlink_category=\nshow_vote=\nshow_author=\nshow_create_date=\nshow_modify_date=\nshow_pdf_icon=\nshow_print_icon=\nshow_email_icon=\nlanguage=\nkeyref=\nreadmore=",
                    Version = 1,
                    ParentId = 0,
                    Ordering = index,
                    MetaKey = string.Empty,
                    MetaDesc = string.Empty,
                    Access = 0,
                    Hits = 0,
                    Metadata = "robots=\nauthor="
                };

                _context.JosContents.Add(item);
                await _context.SaveChangesAsync();

                item.Alias = AliasGenerator.Generate(item.Id);
                await _context.SaveChangesAsync();

                _logger.Information("Created content item: {ItemId} - Title: {Title}", item.Id, itemDto.Title);
            }
        }

        // Возвращаем созданное мероприятие напрямую
        var contentItems = await _context.JosContents
            .Where(c => c.CatId == categoryId)
            .OrderBy(c => c.Ordering)
            .ThenBy(c => c.Id)
            .ToListAsync();

        var contentDtos = contentItems.Select(c => new EventContentItemDto(
            Id: c.Id,
            Title: c.Title,
            FileUrl: EventHtmlParser.ExtractFileUrl(c.Introtext) ?? string.Empty
        )).ToList();

        return new EventDto(
            SectionId: dto.SectionId,
            CategoryId: categoryId,
            ContentItems: contentDtos
        );
    }

    public async Task<EventDto?> UpdateEventAsync(int categoryId, EventUpdateDto dto)
    {
        // Проверяем, существует ли категория и относится ли к event_editor
        var eventSections = await _context.JosSections
            .Where(s => s.Description.Contains("event_editor") && s.Published == 1)
            .ToListAsync();

        if (!eventSections.Any())
            return null;

        var sectionIds = eventSections.Select(s => s.Id).Select(Id => Id.ToString()).ToList();

        // Фильтруем в памяти (Contains(List<string>) не переводится в SQL для MySQL)
        var allCategories = await _context.JosCategories.ToListAsync();
        var category = allCategories.FirstOrDefault(c => c.Id == categoryId && sectionIds.Contains(c.Section));

        if (category == null)
            return null;

        // Получаем все ContentItems для этой категории
        var existingItems = await _context.JosContents
            .Where(c => c.CatId == categoryId)
            .ToListAsync();

        // Обновляем SectionId у content items
        if (dto.SectionId != null)
        {
            foreach (var item in existingItems)
            {
                item.SectionId = dto.SectionId.Value;
            }
        }

        // Обработка элементов контента
        if (dto.ContentItems != null)
        {
            // Валидация ContentItems
            foreach (var itemDto in dto.ContentItems)
            {
                if (string.IsNullOrWhiteSpace(itemDto.Title))
                {
                    throw new ArgumentException("Content item Title не может быть пустым");
                }
            }

            // Получаем текущие ID элементов для этой категории
            var currentItems = await _context.JosContents
                .Where(c => c.CatId == categoryId)
                .ToListAsync();

            var currentIds = currentItems.Select(c => c.Id).ToList();
            var submittedIds = dto.ContentItems.Where(x => x.Id > 0).Select(x => x.Id).ToList();

            // Сначала обновляем существующие элементы
            foreach (var (itemDto, index) in dto.ContentItems.Select((value, i) => (value, i)))
            {
                if (itemDto.Id > 0)
                {
                    // Обновляем существующий элемент
                    var existingItem = await _context.JosContents.FindAsync(itemDto.Id);
                    if (existingItem != null)
                    {
                        existingItem.Title = itemDto.Title!;
                        existingItem.Introtext = itemDto.FileUrl != null 
                            ? EventHtmlParser.WrapFileUrlInHtml(itemDto.FileUrl) 
                            : string.Empty;
                        existingItem.Ordering = index;
                        existingItem.Modified = DateTime.Now;
                        existingItem.ModifiedBy = 62;
                    }
                }
            }

            // Удаляем элементы, которых нет в списке
            var itemsToDelete = currentIds.Where(itemId => !submittedIds.Contains(itemId)).ToList();
            foreach (var itemId in itemsToDelete)
            {
                var item = await _context.JosContents.FindAsync(itemId);
                if (item != null)
                {
                    _context.JosContents.Remove(item);
                }
            }

            // Создаем новые элементы
            foreach (var (itemDto, index) in dto.ContentItems.Select((value, i) => (value, i)))
            {
                if (itemDto.Id <= 0)
                {
                    // Создаем новый элемент
                    var firstItem = currentItems.FirstOrDefault();
                    var newItem = new JosContent
                    {
                        Title = itemDto.Title!,
                        Alias = string.Empty,
                        TitleAlias = string.Empty,
                        Introtext = itemDto.FileUrl != null 
                            ? EventHtmlParser.WrapFileUrlInHtml(itemDto.FileUrl) 
                            : string.Empty,
                        Fulltext = string.Empty,
                        State = 1,
                        SectionId = firstItem?.SectionId ?? dto.SectionId ?? 0,
                        Mask = 0,
                        CatId = categoryId,
                        Created = DateTime.Now,
                        CreatedBy = 62,
                        CreatedByAlias = string.Empty,
                        Modified = DateTime.Now,
                        ModifiedBy = 62,
                        CheckedOut = 0,
                        CheckedOutTime = DateTime.MinValue,
                        PublishUp = DateTime.Now,
                        PublishDown = DateTime.MaxValue,
                        Images = string.Empty,
                        Urls = string.Empty,
                        Attribs = "show_title=\nlink_titles=\nshow_intro=\nshow_section=\nlink_section=\nshow_category=\nlink_category=\nshow_vote=\nshow_author=\nshow_create_date=\nshow_modify_date=\nshow_pdf_icon=\nshow_print_icon=\nshow_email_icon=\nlanguage=\nkeyref=\nreadmore=",
                        Version = 1,
                        ParentId = 0,
                        Ordering = index,
                        MetaKey = string.Empty,
                        MetaDesc = string.Empty,
                        Access = 0,
                        Hits = 0,
                        Metadata = "robots=\nauthor="
                    };

                    _context.JosContents.Add(newItem);
                    await _context.SaveChangesAsync();

                    newItem.Alias = AliasGenerator.Generate(newItem.Id);
                    await _context.SaveChangesAsync();
                }
            }
        }

        await _context.SaveChangesAsync();

        _logger.Information("Event updated: CategoryId: {CategoryId}", categoryId);

        // Возвращаем обновлённое мероприятие напрямую из категории
        var contentItems = await _context.JosContents
            .Where(c => c.CatId == categoryId)
            .OrderByDescending(c => c.PublishUp)
            .ToListAsync();

        var contentDtos = contentItems.Select(c => new EventContentItemDto(
            Id: c.Id,
            Title: c.Title,
            FileUrl: EventHtmlParser.ExtractFileUrl(c.Introtext) ?? string.Empty
        )).ToList();

        var sectionId = int.TryParse(category.Section, out var sid) ? sid : 0;

        return new EventDto(
            SectionId: sectionId,
            CategoryId: category.Id,
            ContentItems: contentDtos
        );
    }

    public async Task<bool> DeleteEventAsync(int categoryId)
    {
        try
        {
            // Проверяем, существует ли категория
            var category = await _context.JosCategories.FindAsync(categoryId);
            if (category == null)
                return false;

            // Удаляем все ContentItems для этой категории
            var contentItems = await _context.JosContents
                .Where(c => c.CatId == categoryId)
                .ToListAsync();

            if (contentItems.Any())
            {
                _context.JosContents.RemoveRange(contentItems);
            }

            // Удаляем категорию
            _context.JosCategories.Remove(category);
            await _context.SaveChangesAsync();

            _logger.Information("Event deleted: CategoryId: {CategoryId}", categoryId);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error deleting event: CategoryId: {CategoryId}", categoryId);
            return false;
        }
    }

    private EventDto ToEventDtoEmpty(int sectionId, int categoryId)
    {
        return new EventDto(
            SectionId: sectionId,
            CategoryId: categoryId,
            ContentItems: new List<EventContentItemDto>()
        );
    }

    private EventDto ToEventDto(IGrouping<int, JosContent> group)
    {
        // IGrouping всегда содержит минимум один элемент, firstItem != null
        var firstItem = group.First();

        var contentItems = group
            .Select(c => new EventContentItemDto(
                Id: c.Id,
                Title: c.Title,
                FileUrl: EventHtmlParser.ExtractFileUrl(c.Introtext) ?? string.Empty
            ))
            .ToList();

        return new EventDto(
            SectionId: firstItem.SectionId,
            CategoryId: group.Key,
            ContentItems: contentItems
        );
    }
}
