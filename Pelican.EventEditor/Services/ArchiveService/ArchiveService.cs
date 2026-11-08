using Microsoft.Extensions.Options;
using Pelican.Banners.DTOs;
using Pelican.Banners.Services.BannersService;
using Serilog;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Pelican.Banners.Services.ArchiveService;

/// <summary>
/// Реализация сервиса архива через Pelican.Proxy HTTP API
/// </summary>
public class ArchiveService : IArchiveService
{
    private readonly HttpClient _httpClient;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly Serilog.ILogger _logger;
    private readonly IBannersService _bannersService;

    public ArchiveService(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<BannersService.ProxyServiceOptions> options,
        IHttpContextAccessor httpContextAccessor,
        Serilog.ILogger logger,
        IBannersService bannersService)
    {
        _httpClient = httpClientFactory.CreateClient("ProxyService");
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

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, string operation)
    {
        try
        {
            return await _httpClient.SendAsync(
                request,
                _httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None);
        }
        catch (OperationCanceledException) when (_httpContextAccessor.HttpContext?.RequestAborted.IsCancellationRequested == true)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.Error("Pelican.Proxy failed during {Operation} with category {ErrorCategory}, type {ErrorType}, TraceId={TraceId}",
                operation,
                exception is OperationCanceledException ? "Timeout" : exception is HttpRequestException ? "HttpRequest" : "Unexpected",
                exception.GetType().Name,
                System.Diagnostics.Activity.Current?.TraceId.ToString());
            throw;
        }
    }

    public async Task<List<CategoryDto>> GetCategoriesAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/categories");
        AddAuthHeader(request);
        using var response = await SendAsync(request, "get archive categories");
        await EnsureSuccessAsync(response, "get archive categories");

        var allCategories = await response.Content.ReadFromJsonAsync<List<CategoryDto>>();
        return allCategories?.Where(c => c.Section == "33").ToList() ?? new List<CategoryDto>();
    }

    public async Task<CategoryDto> CreateCategoryAsync(string title, int sectionId = 33)
    {
        _logger.Information("Creating archive category for section {SectionId}", sectionId);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/categories");
        AddAuthHeader(request);
        request.Content = new StringContent(
            System.Text.Json.JsonSerializer.Serialize(new { title, section = sectionId.ToString() }),
            System.Text.Encoding.UTF8,
            "application/json");
        
        using var response = await SendAsync(request, "create archive category");
        await EnsureSuccessAsync(response, "create archive category");
        var category = await response.Content.ReadFromJsonAsync<CategoryDto>();
        _logger.Information("Category created: {Id}", category?.Id);
        
        return category ?? throw new InvalidOperationException("Pelican.Proxy returned an empty archive category response.");
    }

    public async Task DeleteCategoryAsync(int categoryId)
    {
        _logger.Information("Deleting category with ID: {CategoryId}", categoryId);
        
        // 1. Получаем все элементы контента этой категории
        var items = await GetContentItemsAsync(categoryId);
        
        // 2. Удаляем каждый элемент
        foreach (var item in items)
        {
            try
            {
                await DeleteContentItemAsync(item.Id);
                _logger.Information("Deleted content item: {ContentId} (category: {CategoryId})", item.Id, categoryId);
            }
            catch (OperationCanceledException) when (_httpContextAccessor.HttpContext?.RequestAborted.IsCancellationRequested == true)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.Warning("Failed to delete archive content item {ContentId} in category {CategoryId}; error category {ErrorCategory} and type {ErrorType}",
                    item.Id,
                    categoryId,
                    ex is OperationCanceledException ? "Timeout" : ex is HttpRequestException ? "HttpRequest" : "Unexpected",
                    ex.GetType().Name);
                // Продолжаем удаление остальных элементов
            }
        }
        
        // 3. Удаляем категорию
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/categories/{categoryId}");
        AddAuthHeader(request);
        
        using var response = await SendAsync(request, "delete archive category");
        await EnsureSuccessAsync(response, "delete archive category");
    }

    public async Task<List<ContentItemDto>> GetContentItemsAsync(int categoryId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/content");
        AddAuthHeader(request);
        
        using var response = await SendAsync(request, "get archive content items");
        await EnsureSuccessAsync(response, "get archive content items");
        
        var allItems = await response.Content.ReadFromJsonAsync<List<ContentItemDto>>();
        var items = allItems?.Where(i => i.CatId == categoryId).ToList() ?? new List<ContentItemDto>();
        
        return items;
    }

    public async Task<ContentItemDto> AddEventToContentAsync(int contentId, string eventType, string url, string startDate, string endDate, Guid? bannerId = null)
    {
        _logger.Information("Archive content update started for item {ContentId}", contentId);
        // Получаем текущий контент
        using var getContentRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/content/{contentId}");
        AddAuthHeader(getContentRequest);
        using var getContentResponse = await SendAsync(getContentRequest, "read archive content");
        await EnsureSuccessAsync(getContentResponse, "read archive content item");
        _logger.Information("Archive content stage completed: read item {ContentId}", contentId);
        
        var contentItem = await getContentResponse.Content.ReadFromJsonAsync<ContentItemDto>();
        if (contentItem == null)
        {
            throw new InvalidOperationException($"Content item with ID {contentId} not found");
        }
        
        // Формируем строку события
        var eventString = FormatEventString(eventType, url, startDate, endDate);
        
        // Добавляем запись в начало HTML-документа
        var newContent = InsertAtBeginning(contentItem.IntroText, eventString);
        
        // Создаём обновлённый объект (record не позволяет менять init-свойства)
        var updatedItem = new ContentItemDto(contentItem.Id, contentItem.Title, newContent, contentItem.CatId);
        
        // Сохраняем обновлённый контент
        using var updateRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/content/{contentId}");
        AddAuthHeader(updateRequest);
        updateRequest.Content = new StringContent(
            System.Text.Json.JsonSerializer.Serialize(updatedItem),
            System.Text.Encoding.UTF8,
            "application/json");
        
        using var updateResponse = await SendAsync(updateRequest, "update archive content");
        await EnsureSuccessAsync(updateResponse, "update archive content item");
        _logger.Information("Archive content stage completed: update item {ContentId}", contentId);
        
        var savedItem = await updateResponse.Content.ReadFromJsonAsync<ContentItemDto>();
        
        // Удаляем баннер, если указан
        if (bannerId.HasValue)
        {
            try
            {
                await _bannersService.DeleteBannerAsync(bannerId.Value);
            }
            catch (OperationCanceledException) when (_httpContextAccessor.HttpContext?.RequestAborted.IsCancellationRequested == true)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.Warning(
                    "Archive content item {ContentId} was updated, but banner compensation failed for {BannerId}; error category {ErrorCategory} and type {ErrorType}",
                    contentId,
                    bannerId.Value,
                    exception is OperationCanceledException ? "Timeout" : exception is HttpRequestException ? "HttpRequest" : "Unexpected",
                    exception.GetType().Name);
            }
        }
        
        return savedItem ?? throw new InvalidOperationException("Pelican.Proxy returned an empty archive content response.");
    }

    private static string FormatEventString(string eventType, string url, string startDate, string endDate)
    {
        var linkText = $"{eventType} ({startDate} - {endDate}г.)";
        return $"<a href=\"{url}\" target=\"_blank\">{linkText}</a>";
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

    public async Task<ContentItemDto> CreateContentItemAsync(string title, int catId)
    {
        _logger.Information("Creating archive content item for category {CatId}", catId);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/content");
        AddAuthHeader(request);
        request.Content = new StringContent(
            System.Text.Json.JsonSerializer.Serialize(new { title, catid = catId, introText = "" }),
            System.Text.Encoding.UTF8,
            "application/json");
        
        using var response = await SendAsync(request, "create archive content item");
        await EnsureSuccessAsync(response, "create archive content item");
        
        var item = await response.Content.ReadFromJsonAsync<ContentItemDto>();
        _logger.Information("Content item created: {Id}", item?.Id);
        
        return item ?? throw new InvalidOperationException("Pelican.Proxy returned an empty archive content response.");
    }

    public async Task DeleteContentItemAsync(int contentId)
    {
        _logger.Information("Deleting content item with ID: {ContentId}", contentId);
        
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/content/{contentId}");
        AddAuthHeader(request);
        
        using var response = await SendAsync(request, "delete archive content item");
        await EnsureSuccessAsync(response, "delete archive content item");
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, string operation)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var statusCode = (int)response.StatusCode;
        _logger.Error("Downstream dependency Pelican.Proxy failed during {Operation} with status {StatusCode} TraceId={TraceId}",
            operation, statusCode, System.Diagnostics.Activity.Current?.TraceId.ToString());
        throw new HttpRequestException(
            $"Pelican.Proxy failed during {operation} with status {statusCode}.",
            null,
            response.StatusCode);
    }
}
