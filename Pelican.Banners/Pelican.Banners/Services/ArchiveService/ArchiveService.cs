using Microsoft.Extensions.Options;
using Pelican.Banners.DTOs;
using Pelican.Banners.Services.BannersService;
using Serilog;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Pelican.Banners.Services.ArchiveService;

/// <summary>
/// Реализация сервиса архива через VectorMySQLProxy HTTP API
/// </summary>
public class ArchiveService : IArchiveService
{
    private readonly HttpClient _httpClient;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly Serilog.ILogger _logger;
    private readonly IBannersService _bannersService;

    public ArchiveService(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<BannersService.VectorMySQLProxyOptions> options,
        IHttpContextAccessor httpContextAccessor,
        Serilog.ILogger logger,
        IBannersService bannersService)
    {
        _httpClient = httpClientFactory.CreateClient("VectorMySQLProxy");
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
        _bannersService = bannersService;
    }

    private void AddAuthHeader(HttpRequestMessage request)
    {
        var authHeader = _httpContextAccessor.HttpContext?.Request?.Headers?.Authorization.ToString();
        if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", authHeader.Substring(7).Trim());
        }
    }

    public async Task<List<CategoryDto>> GetCategoriesAsync()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/categories");
        AddAuthHeader(request);
        
        var response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();
        
        var allCategories = await response.Content.ReadFromJsonAsync<List<CategoryDto>>();
        var categories = allCategories?.Where(c => c.Section == "33").ToList() ?? new List<CategoryDto>();
        
        return categories;
    }

    public async Task<CategoryDto> CreateCategoryAsync(string title, int sectionId = 33)
    {
        _logger.Information("Creating category: {Title} for section: {SectionId}", title, sectionId);
        
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/categories");
        AddAuthHeader(request);
        request.Content = new StringContent(
            System.Text.Json.JsonSerializer.Serialize(new { title, sectionId }),
            System.Text.Encoding.UTF8,
            "application/json");
        
        var response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();
        
        var category = await response.Content.ReadFromJsonAsync<CategoryDto>();
        _logger.Information("Category created: {Id}", category?.Id);
        
        return category!;
    }

    public async Task<List<ContentItemDto>> GetContentItemsAsync(int categoryId)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/content");
        AddAuthHeader(request);
        
        var response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();
        
        var allItems = await response.Content.ReadFromJsonAsync<List<ContentItemDto>>();
        var items = allItems?.Where(i => i.CatId == categoryId).ToList() ?? new List<ContentItemDto>();
        
        return items;
    }

    public async Task<ContentItemDto> AddEventToContentAsync(int contentId, string eventType, DateTime startDate, DateTime endDate, Guid? bannerId = null)
    {
        // Получаем текущий контент
        var getContentRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/content/{contentId}");
        AddAuthHeader(getContentRequest);
        var getContentResponse = await _httpClient.SendAsync(getContentRequest);
        getContentResponse.EnsureSuccessStatusCode();
        
        var contentItem = await getContentResponse.Content.ReadFromJsonAsync<ContentItemDto>();
        if (contentItem == null)
        {
            throw new InvalidOperationException($"Content item with ID {contentId} not found");
        }
        
        // Формируем строку события
        var eventString = FormatEventString(eventType, startDate, endDate);
        
        // Добавляем запись в начало HTML-документа
        var newContent = InsertAtBeginning(contentItem.IntroText, eventString);
        
        // Создаём обновлённый объект (record не позволяет менять init-свойства)
        var updatedItem = new ContentItemDto(contentItem.Id, contentItem.Title, newContent, contentItem.CatId);
        
        // Сохраняем обновлённый контент
        var updateRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/content/{contentId}");
        AddAuthHeader(updateRequest);
        updateRequest.Content = new StringContent(
            System.Text.Json.JsonSerializer.Serialize(updatedItem),
            System.Text.Encoding.UTF8,
            "application/json");
        
        var updateResponse = await _httpClient.SendAsync(updateRequest);
        updateResponse.EnsureSuccessStatusCode();
        
        var savedItem = await updateResponse.Content.ReadFromJsonAsync<ContentItemDto>();
        
        // Удаляем баннер, если указан
        if (bannerId.HasValue)
        {
            try
            {
                await _bannersService.DeleteBannerAsync(bannerId.Value);
            }
            catch
            {
                // Игнорируем ошибки удаления баннера
            }
        }
        
        return savedItem!;
    }

    private static string FormatEventString(string eventType, DateTime startDate, DateTime endDate)
    {
        var startFormatted = startDate.ToString("dd.MM.yyyy");
        var endFormatted = endDate.ToString("dd.MM.yyyy");
        return $"{eventType} ({startFormatted} - {endFormatted}г.)";
    }

    private static string InsertAtBeginning(string html, string text)
    {
        // Если HTML пустой или null, возвращаем текст в параграфе
        if (string.IsNullOrWhiteSpace(html))
        {
            return $"<p>{text}</p>";
        }
        
        // Проверяем, есть ли открывающий тег <p>
        var lowerHtml = html.ToLowerInvariant();
        var pIndex = lowerHtml.IndexOf("<p>");
        
        if (pIndex >= 0)
        {
            // Вставляем текст перед первым <p>
            return html.Insert(pIndex, $"<p>{text}</p><br>");
        }
        
        // Если нет <p>, оборачиваем текст и вставляем в начало
        return $"<p>{text}</p><br>{html}";
    }
}
