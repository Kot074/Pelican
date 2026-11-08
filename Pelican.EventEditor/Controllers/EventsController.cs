using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Common;
using Pelican.Events.Models;
namespace Pelican.Events.Controllers;

[Route("api/[controller]")]
[ApiController]
public class EventsController : ProxyControllerBase
{
    public EventsController(
        IHttpClientFactory httpClientFactory,
        IProxyExceptionHandler exceptionHandler,
        ILogger<EventsController> logger)
        : base(httpClientFactory, exceptionHandler, logger, "Pelican.Proxy")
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
            // 1. ╨Ю╨▒╨╜╨╛╨▓╨╗╤П╨╡╨╝ ╨╜╨░╨╖╨▓╨░╨╜╨╕╨╡ ╨║╨░╤В╨╡╨│╨╛╤А╨╕╨╕, ╨╡╤Б╨╗╨╕ ╤Г╨║╨░╨╖╨░╨╜╨╛
            var categoryUpdated = false;
            var originalCategoryTitle = string.Empty;
            if (!string.IsNullOrEmpty(dto.CategoryTitle))
            {
                // ╨б╨╛╤Е╤А╨░╨╜╤П╨╡╨╝ ╨╛╤А╨╕╨│╨╕╨╜╨░╨╗╤М╨╜╨╛╨╡ ╨╜╨░╨╖╨▓╨░╨╜╨╕╨╡ ╨┤╨╗╤П ╨╛╤В╨║╨░╤В╨░
                var getRequest = CreateProxyRequest($"/api/events/{categoryId}");
                var getResponse = await CreateProxyClient().SendAsync(getRequest);
                if (getResponse.IsSuccessStatusCode)
                {
                    var currentEvent = await getResponse.Content.ReadFromJsonAsync<EventDto>();
                    originalCategoryTitle = currentEvent?.CategoryTitle ?? string.Empty;
                }

                // ╨Ю╨▒╨╜╨╛╨▓╨╗╤П╨╡╨╝ ╨║╨░╤В╨╡╨│╨╛╤А╨╕╤О
                var categoryRequest = CreateProxyRequest($"/api/categories/{categoryId}", HttpMethod.Put, new { Title = dto.CategoryTitle });
                var categoryResponse = await CreateProxyClient().SendAsync(categoryRequest);
                if (!categoryResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("Event update failed at category stage for {CategoryId}, status {StatusCode}", categoryId, (int)categoryResponse.StatusCode);
                    return StatusCode(500, "Failed to update category");
                }
                categoryUpdated = true;
            }

            // 2. ╨Ю╨▒╨╜╨╛╨▓╨╗╤П╨╡╨╝ ╨╝╨╡╤А╨╛╨┐╤А╨╕╤П╤В╨╕╨╡ (╤Б╨╛╨┤╨╡╤А╨╢╨╕╨╝╨╛╨╡)
            var request = CreateProxyRequest($"/api/events/{categoryId}", HttpMethod.Put, dto);
            var response = await CreateProxyClient().SendAsync(request);

            // 3. ╨Ю╤В╨║╨░╤В ╨║╨░╤В╨╡╨│╨╛╤А╨╕╨╕, ╨╡╤Б╨╗╨╕ ╨╝╨╡╤А╨╛╨┐╤А╨╕╤П╤В╨╕╨╡ ╨╜╨╡ ╨╛╨▒╨╜╨╛╨▓╨╕╨╗╨╛╤Б╤М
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
                catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception rollbackEx)
                {
                    _logger.LogError("Failed to rollback category update for {CategoryId}; error type {ErrorType} TraceId={TraceId}",
                        categoryId,
                        rollbackEx.GetType().Name,
                        System.Diagnostics.Activity.Current?.TraceId.ToString());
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