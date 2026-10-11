using Microsoft.Extensions.Options;
using Serilog;
using System.Net;
using System.Net.Http.Headers;

namespace Pelican.Banners.Services.FTPVectorProxyService;

/// <summary>
/// Опции конфигурации FTP VectorProxy-сервиса
/// </summary>
public class FTPVectorProxyOptions
{
    public string BaseUrl { get; set; } = string.Empty;
}

/// <summary>
/// Сервис для работы с FTP через VectorFTPProxy
/// </summary>
public interface IFTPVectorProxyService
{
    Task<string> UploadFileAsync(Stream fileStream, string remotePath);
}

/// <summary>
/// Реализация сервиса загрузки файлов на FTP
/// </summary>
public class FTPVectorProxyService : IFTPVectorProxyService
{
    private readonly HttpClient _httpClient;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly Serilog.ILogger _logger;

    public FTPVectorProxyService(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<FTPVectorProxyOptions> options,
        IHttpContextAccessor httpContextAccessor,
        Serilog.ILogger logger)
    {
        _httpClient = httpClientFactory.CreateClient("FTPVectorProxy");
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
        _logger.Information("[{CorrelationId}] Uploading file to FTP: {RemotePath}", correlationId, remotePath);
        
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/files?path={remotePath}");
        
        var token = GetAuthToken();
        if (!string.IsNullOrEmpty(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        
        request.Content = new StreamContent(fileStream);
        request.Content.Headers.ContentType = null; // Пусть HttpClient определит автоматически

        try
        {
            var response = await _httpClient.SendAsync(request);
            
            if (response.IsSuccessStatusCode)
            {
                _logger.Information("[{CorrelationId}] File uploaded successfully: {RemotePath}", correlationId, remotePath);
                return remotePath;
            }
            
            var errorContent = await response.Content.ReadAsStringAsync();
            _logger.Error("[{CorrelationId}] FTP upload failed: {StatusCode} - {Error}", correlationId, response.StatusCode, errorContent);
            throw new HttpRequestException($"FTP upload failed: {(int)response.StatusCode} {response.ReasonPhrase}");
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            _logger.Error(ex, "[{CorrelationId}] Timeout uploading file to FTP: {RemotePath}", correlationId, remotePath);
            throw;
        }
        catch (HttpRequestException ex)
        {
            _logger.Error(ex, "[{CorrelationId}] HTTP error uploading file to FTP: {RemotePath}", correlationId, remotePath);
            throw;
        }
    }
}
