using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Common;
using Pelican.Events.Models;
using System.Net;
using System.Net.Http.Json;

namespace Pelican.Events.Controllers;

[Route("api/[controller]")]
[ApiController]
public class EventsController : ProxyControllerBase
{
    public EventsController(
        IHttpClientFactory httpClientFactory,
        IProxyExceptionHandler exceptionHandler,
        ILogger<EventsController> logger)
        : base(httpClientFactory, exceptionHandler, logger, "VectorMySQLProxy")
    {
    }

    // GET /api/events
    [HttpGet]
    public async Task<IActionResult> GetAllEvents()
    {
        try
        {
            var client = CreateProxyClient();
            var request = CreateProxyRequest("/api/events");
            var response = await client.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var events = await response.Content.ReadFromJsonAsync<List<EventDto>>();
                await FillTitlesAsync(events ?? new List<EventDto>());
                return Ok(events);
            }
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // GET /api/events/{categoryId}
    [HttpGet("{categoryId}")]
    public async Task<IActionResult> GetEvent(int categoryId)
    {
        try
        {
            var client = CreateProxyClient();
            var request = CreateProxyRequest($"/api/events/{categoryId}");
            var response = await client.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var eventDto = await response.Content.ReadFromJsonAsync<EventDto>();
                if (eventDto != null)
                {
                    await FillTitlesAsync(new List<EventDto> { eventDto });
                    return Ok(eventDto);
                }
                return NotFound();
            }
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // POST /api/events
    [HttpPost]
    public async Task<IActionResult> CreateEvent([FromBody] EventCreateDto dto)
    {
        try
        {
            var client = CreateProxyClient();
            var request = CreateProxyRequest("/api/events", HttpMethod.Post, dto);
            var response = await client.SendAsync(request);
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // PUT /api/events/{categoryId}
    [HttpPut("{categoryId}")]
    public async Task<IActionResult> UpdateEvent(int categoryId, [FromBody] EventUpdateDto dto)
    {
        try
        {
            // 1. Обновляем название категории, если указано
            var categoryUpdated = false;
            var originalCategoryTitle = string.Empty;
            if (!string.IsNullOrEmpty(dto.CategoryTitle))
            {
                // Сохраняем оригинальное название для отката
                var getRequest = CreateProxyRequest($"/api/events/{categoryId}");
                var getResponse = await CreateProxyClient().SendAsync(getRequest);
                if (getResponse.IsSuccessStatusCode)
                {
                    var currentEvent = await getResponse.Content.ReadFromJsonAsync<EventDto>();
                    originalCategoryTitle = currentEvent?.CategoryTitle ?? string.Empty;
                }

                // Обновляем категорию
                var categoryRequest = CreateProxyRequest($"/api/categories/{categoryId}", HttpMethod.Put, new { Title = dto.CategoryTitle });
                var categoryResponse = await CreateProxyClient().SendAsync(categoryRequest);
                if (!categoryResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("Failed to update category {CategoryId}", categoryId);
                    return StatusCode(500, "Failed to update category");
                }
                categoryUpdated = true;
            }

            // 2. Обновляем мероприятие (содержимое)
            var request = CreateProxyRequest($"/api/events/{categoryId}", HttpMethod.Put, dto);
            var response = await CreateProxyClient().SendAsync(request);

            // 3. Откат категории, если мероприятие не обновилось
            if (!response.IsSuccessStatusCode && categoryUpdated)
            {
                try
                {
                    _logger.LogWarning("Rolling back category update for {CategoryId}", categoryId);

                    if (!string.IsNullOrEmpty(originalCategoryTitle))
                    {
                        var rollbackRequest = CreateProxyRequest($"/api/categories/{categoryId}", HttpMethod.Put, new { Title = originalCategoryTitle });
                        await CreateProxyClient().SendAsync(rollbackRequest);
                    }
                }
                catch (Exception rollbackEx)
                {
                    _logger.LogError(rollbackEx, "Failed to rollback category update for {CategoryId}", categoryId);
                }

                return StatusCode((int)response.StatusCode, "Failed to update event");
            }

            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // DELETE /api/events/{categoryId}
    [HttpDelete("{categoryId}")]
    public async Task<IActionResult> DeleteEvent(int categoryId)
    {
        try
        {
            var client = CreateProxyClient();
            var request = CreateProxyRequest($"/api/events/{categoryId}", HttpMethod.Delete);
            var response = await client.SendAsync(request);
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    private async Task FillTitlesAsync(List<EventDto> events)
    {
        if (events == null || !events.Any()) return;

        var sectionIds = events.Select(e => e.SectionId).Distinct().ToList();
        var categoryIds = events.Select(e => e.CategoryId).Distinct().ToList();

        var sectionTitles = await GetDictionaryAsync("/api/sections");
        var categoryTitles = await GetDictionaryAsync("/api/categories");

        foreach (var ev in events)
        {
            sectionTitles.TryGetValue(ev.SectionId, out var sectionTitle);
            categoryTitles.TryGetValue(ev.CategoryId, out var categoryTitle);

            ev.SectionTitle = sectionTitle ?? string.Empty;
            ev.CategoryTitle = categoryTitle ?? string.Empty;
        }
    }
}
