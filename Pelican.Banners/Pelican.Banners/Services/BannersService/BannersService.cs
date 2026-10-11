using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pelican.Banners.DTOs;
using Serilog;
using System.Net.Http.Json;

namespace Pelican.Banners.Services.BannersService;

/// <summary>
/// Опции конфигурации VectorMySQLProxy-сервиса
/// </summary>
public class VectorMySQLProxyOptions
{
    public string BaseUrl { get; set; } = string.Empty;
}

/// <summary>
/// Реализация сервиса работы с афишами через VectorMySQLProxy HTTP API
/// </summary>
public class BannersService : IBannersService
{
    private readonly HttpClient _httpClient;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly Serilog.ILogger _logger;

    public BannersService(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<VectorMySQLProxyOptions> options,
        IHttpContextAccessor httpContextAccessor,
        Serilog.ILogger logger)
    {
        _httpClient = httpClientFactory.CreateClient("VectorMySQLProxy");
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    private string? GetAuthToken()
    {
        var authHeader = _httpContextAccessor.HttpContext?.Request?.Headers?.Authorization.ToString();
        // Извлекаем только токен, убираем "Bearer " префикс
        if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return authHeader.Substring(7).Trim();
        }
        return null;
    }

    private void AddAuthHeader(HttpRequestMessage request)
    {
        var token = GetAuthToken();
        if (!string.IsNullOrEmpty(token))
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        }
    }

    private async Task<T> HandleResponseAsync<T>(HttpResponseMessage response, Func<HttpResponseMessage, Task<T>> successHandler)
    {
        if (response.IsSuccessStatusCode)
        {
            return await successHandler(response);
        }

        var errorContent = await response.Content.ReadAsStringAsync();
        var statusCode = (int)response.StatusCode;
        var errorMessage = $"External service error: {(int)response.StatusCode} {response.ReasonPhrase ?? "Unknown"}";

        throw new HttpRequestException(errorMessage, null, response.StatusCode);
    }

    public async Task<List<BannerDto>> GetBannersAsync(int side)
    {
        var correlationId = _httpContextAccessor.HttpContext?.Items["CorrelationId"]?.ToString() ?? "unknown";
        _logger.Information("[{CorrelationId}] Getting banners for side: {Side}", correlationId, side);
        
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/banners?side={side}");
        AddAuthHeader(request);

        var response = await _httpClient.SendAsync(request);
        return await HandleResponseAsync(response, async r =>
        {
            var banners = await r.Content.ReadFromJsonAsync<List<BannerDto>>();
            _logger.Information("[{CorrelationId}] Retrieved {Count} banners", correlationId, banners?.Count ?? 0);
            return banners ?? new List<BannerDto>();
        });
    }

    public async Task<BannerDto?> GetBannerByIdAsync(Guid id)
    {
        var correlationId = _httpContextAccessor.HttpContext?.Items["CorrelationId"]?.ToString() ?? "unknown";
        _logger.Information("[{CorrelationId}] Getting banner by ID: {Id}", correlationId, id);
        
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/banners/{id}");
        AddAuthHeader(request);

        var response = await _httpClient.SendAsync(request);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _logger.Warning("[{CorrelationId}] Banner not found: {Id}", correlationId, id);
            return null;
        }
        return await HandleResponseAsync(response, r => r.Content.ReadFromJsonAsync<BannerDto>());
    }

    public async Task<BannerDto> CreateBannerAsync(BannerCreateDto dto)
    {
        var correlationId = _httpContextAccessor.HttpContext?.Items["CorrelationId"]?.ToString() ?? "unknown";
        _logger.Information("[{CorrelationId}] Creating new banner", correlationId);
        
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/banners");
        AddAuthHeader(request);
        request.Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(dto), System.Text.Encoding.UTF8, "application/json");

        var response = await _httpClient.SendAsync(request);
        var result = await HandleResponseAsync(response, r => r.Content.ReadFromJsonAsync<BannerDto>());
        return result!;
    }

    public async Task<BannerDto?> UpdateBannerAsync(Guid id, BannerUpdateDto dto)
    {
        var correlationId = _httpContextAccessor.HttpContext?.Items["CorrelationId"]?.ToString() ?? "unknown";
        _logger.Information("[{CorrelationId}] Updating banner: {Id}", correlationId, id);
        
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/banners/{id}");
        AddAuthHeader(request);
        request.Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(dto), System.Text.Encoding.UTF8, "application/json");

        var response = await _httpClient.SendAsync(request);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _logger.Warning("[{CorrelationId}] Banner not found for update: {Id}", correlationId, id);
            return null;
        }
        return await HandleResponseAsync(response, r => r.Content.ReadFromJsonAsync<BannerDto>());
    }

    public async Task<BannerDto?> UpdateBannerWithSideCheckAsync(Guid id, BannerUpdateDto dto)
    {
        var correlationId = _httpContextAccessor.HttpContext?.Items["CorrelationId"]?.ToString() ?? "unknown";
        
        // 1. Получить текущую афишу
        var existingBanner = await GetBannerByIdAsync(id);
        if (existingBanner == null)
        {
            _logger.Warning("[{CorrelationId}] Banner not found for update: {Id}", correlationId, id);
            return null;
        }
        
        // 2. Проверить, изменилась ли сторона
        if (dto.Side.HasValue && dto.Side.Value != existingBanner.Side)
        {
            var oldSide = existingBanner.Side;
            var newSide = dto.Side.Value;
            
            _logger.Information("[{CorrelationId}] Side change detected: {OldSide} -> {NewSide} for banner {Id}", 
                correlationId, oldSide, newSide, id);
            
            // 3. Удалить афишу со старой стороны
            var deleted = await DeleteBannerAsync(id);
            if (!deleted)
            {
                _logger.Error("[{CorrelationId}] Failed to delete banner from old side: {Id}", correlationId, id);
                throw new InvalidOperationException($"Failed to delete banner from side {oldSide}");
            }
            
            // 4. Создать новую афишу на новой стороне с обновлёнными данными
            var createDto = new BannerCreateDto(
                Side: newSide,
                Url: dto.Url ?? existingBanner.Url,
                Color: dto.Color ?? existingBanner.Color,
                Type: dto.Type ?? existingBanner.Type,
                Title: dto.Title ?? existingBanner.Title,
                StartDate: dto.StartDate ?? existingBanner.StartDate ?? DateTime.UtcNow,
                EndDate: dto.EndDate ?? existingBanner.EndDate
            );
            
            var newBanner = await CreateBannerAsync(createDto);
            
            _logger.Information("[{CorrelationId}] Banner moved from side {OldSide} to {NewSide}", 
                correlationId, oldSide, newSide);
            
            return newBanner;
        }
        
        // 5. Если сторона не изменилась — обычное обновление
        _logger.Information("[{CorrelationId}] Updating banner without side change: {Id}", correlationId, id);
        return await UpdateBannerAsync(id, dto);
    }

    public async Task<bool> DeleteBannerAsync(Guid id)
    {
        var correlationId = _httpContextAccessor.HttpContext?.Items["CorrelationId"]?.ToString() ?? "unknown";
        _logger.Information("[{CorrelationId}] Deleting banner: {Id}", correlationId, id);
        
        var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/banners/{id}");
        AddAuthHeader(request);

        var response = await _httpClient.SendAsync(request);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _logger.Warning("[{CorrelationId}] Banner not found for deletion: {Id}", correlationId, id);
            return false;
        }
        await HandleResponseAsync(response, _ => Task.FromResult(true));
        return true;
    }

    public async Task<int> MigrateBannersAsync()
    {
        var correlationId = _httpContextAccessor.HttpContext?.Items["CorrelationId"]?.ToString() ?? "unknown";
        _logger.Information("[{CorrelationId}] Starting banner migration", correlationId);
        
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/banners/migrate");
        AddAuthHeader(request);

        var response = await _httpClient.SendAsync(request);
        var count = await HandleResponseAsync(response, r => r.Content.ReadFromJsonAsync<int>()!);
        
        _logger.Information("[{CorrelationId}] Migration completed: {Count} banners migrated", correlationId, count);
        return count;
    }
}
