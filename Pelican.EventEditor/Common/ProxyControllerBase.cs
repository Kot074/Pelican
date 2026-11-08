using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Models;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Pelican.Events.Common;

/// <summary>
/// Базовый контроллер для проксирования запросов к другим сервисам.
/// Содержит общие методы: извлечение JWT-токена, маппинг HTTP-ответов, создание прокси-запросов.
/// </summary>
public abstract class ProxyControllerBase : ControllerBase
{
    protected readonly IHttpClientFactory _httpClientFactory;
    protected readonly IProxyExceptionHandler _exceptionHandler;
    protected readonly ILogger _logger;
    protected readonly string _proxyServiceName;

    protected ProxyControllerBase(
        IHttpClientFactory httpClientFactory,
        IProxyExceptionHandler exceptionHandler,
        ILogger logger,
        string proxyServiceName)
    {
        _httpClientFactory = httpClientFactory;
        _exceptionHandler = exceptionHandler;
        _logger = logger;
        _proxyServiceName = proxyServiceName;
    }

    /// <summary>
    /// Извлекает Bearer-токен из Authorization заголовка.
    /// </summary>
    protected string? GetToken()
    {
        var authHeader = HttpContext.Request.Headers["Authorization"].ToString();
        if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return authHeader.Substring(7).Trim();
        return null;
    }

    /// <summary>
    /// Маппит HttpResponseMessage в IActionResult с полной асинхронной обработкой.
    /// </summary>
    protected async Task<IActionResult> MapResponseAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            if (response.StatusCode == HttpStatusCode.NoContent)
                return NoContent();

            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (contentType == "text/plain")
            {
                var content = await response.Content.ReadAsStringAsync();
                return Content(content, "text/plain");
            }

            var result = await response.Content.ReadFromJsonAsync<dynamic>();
            return StatusCode((int)response.StatusCode, result);
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
            return NotFound();

        var (statusCode, message) = _exceptionHandler.HandleProxyError(_proxyServiceName, response);
        response.Dispose();
        return StatusCode(statusCode, message);
    }

    /// <summary>
    /// Создаёт HttpRequestMessage с Bearer-токеном и опциональным JSON-контентом.
    /// </summary>
    protected HttpRequestMessage CreateProxyRequest(string endpoint, HttpMethod? method = null, object? content = null)
    {
        var request = new HttpRequestMessage(method ?? HttpMethod.Get, endpoint);
        var token = GetToken();
        if (!string.IsNullOrEmpty(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        if (content != null)
        {
            request.Content = JsonContent.Create(content);
        }
        return request;
    }

    /// <summary>
    /// Создаёт HttpClient для проксируемого сервиса.
    /// </summary>
    protected HttpClient CreateProxyClient()
    {
        return _httpClientFactory.CreateClient("ProxyService");
    }

    /// <summary>
    /// Получает словарь Id→Title из endpoint (для FillTitles и подобных нужд).
    /// </summary>
    protected async Task<Dictionary<int, string>> GetDictionaryAsync(string endpoint)
    {
        var dict = new Dictionary<int, string>();
        try
        {
            var client = CreateProxyClient();
            var request = CreateProxyRequest(endpoint);
            var response = await client.SendAsync(request, HttpContext.RequestAborted);
            if (response.IsSuccessStatusCode)
            {
                var items = await response.Content.ReadFromJsonAsync<List<SimpleItemDto>>();
                if (items != null)
                {
                    foreach (var item in items)
                    {
                        dict[item.Id] = item.Title;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            if (ex is OperationCanceledException && HttpContext.RequestAborted.IsCancellationRequested)
            {
                throw;
            }

            _logger.LogWarning("Failed to fetch lookup data from Pelican.Proxy; error category {ErrorCategory}",
                ex is OperationCanceledException ? "Timeout" : ex.GetType().Name);
        }
        return dict;
    }
}
