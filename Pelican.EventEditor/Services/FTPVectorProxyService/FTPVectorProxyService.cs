using Microsoft.Extensions.Options;
using Serilog;
using System.Net;
using System.Net.Http.Headers;

namespace Pelican.Banners.Services.ProxyService;

/// <summary>
/// Опции конфигурации FTP VectorProxy-сервиса
/// </summary>
public class ProxyFileServiceOptions
{
    public string BaseUrl { get; set; } = string.Empty;
}

/// <summary>
/// Сервис для работы с файлами сайта через Pelican.Proxy
/// </summary>
public interface IProxyFileService
{
    Task<string> UploadFileAsync(Stream fileStream, string remotePath);
}

/// <summary>
/// Реализация сервиса загрузки файлов на FTP
/// </summary>
public class ProxyFileService : IProxyFileService
{
    private readonly HttpClient _httpClient;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly Serilog.ILogger _logger;

    public ProxyFileService(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<ProxyFileServiceOptions> options,
        IHttpContextAccessor httpContextAccessor,
        Serilog.ILogger logger)
    {
        _httpClient = httpClientFactory.CreateClient("ProxyService");
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    private string? GetAuthToken()
    {
        var authHeader = _httpContextAccessor.HttpContext?.Request?.Headers?.Authorization.ToString();
        if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return authHeader.Substring(7).Trim();
        }
        return null;
    }

    public async Task<string> UploadFileAsync(Stream fileStream, string remotePath)
    {
        var correlationId = _httpContextAccessor.HttpContext?.Items["CorrelationId"]?.ToString() ?? "unknown";
        _logger.Information("[{CorrelationId}] FTP upload started", correlationId);
        
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/files?path={Uri.EscapeDataString(remotePath)}");
        
        var token = GetAuthToken();
        if (!string.IsNullOrEmpty(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        
        request.Content = new StreamContent(fileStream);
        request.Content.Headers.ContentType = null; // Пусть HttpClient определит автоматически

        try
        {
            using var response = await _httpClient.SendAsync(request, _httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None);
            
            if (response.IsSuccessStatusCode)
            {
                _logger.Information("[{CorrelationId}] FTP upload completed", correlationId);
                return remotePath;
            }
            
            throw new HttpRequestException($"Pelican.Proxy FTP upload failed with status {(int)response.StatusCode}.", null, response.StatusCode);
        }
        catch (OperationCanceledException) when (_httpContextAccessor.HttpContext?.RequestAborted.IsCancellationRequested == true)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            _logger.Error("[{CorrelationId}] Pelican.Proxy FTP upload failed with category Timeout and type {ErrorType} TraceId={TraceId}",
                correlationId, exception.GetType().Name, System.Diagnostics.Activity.Current?.TraceId.ToString());
            throw;
        }
        catch (HttpRequestException exception)
        {
            _logger.Error("[{CorrelationId}] Pelican.Proxy FTP upload failed with category {ErrorCategory} and type {ErrorType} TraceId={TraceId}",
                correlationId,
                exception.StatusCode.HasValue ? "HttpStatus" : "HttpRequest",
                exception.GetType().Name,
                System.Diagnostics.Activity.Current?.TraceId.ToString());
            throw;
        }
    }
}
