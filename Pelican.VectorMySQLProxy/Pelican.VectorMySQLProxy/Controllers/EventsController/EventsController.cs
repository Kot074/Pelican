using Microsoft.AspNetCore.Mvc;
using Pelican.VectorMySQLProxy.DTOs;
using Pelican.VectorMySQLProxy.Services.EventsService;

namespace Pelican.VectorMySQLProxy.Controllers.EventsController;

/// <summary>
/// Контроллер для работы с мероприятиями
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class EventsController(IEventsService eventsService) : ControllerBase
{
    /// <summary>
    /// Получение списка всех мероприятий
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<EventDto>>> GetEvents()
    {
        var events = await eventsService.GetEventsAsync();
        return Ok(events);
    }

    /// <summary>
    /// Получение мероприятия по ID
    /// </summary>
    [HttpGet("{categoryId}")]
    public async Task<ActionResult<EventDto>> GetEventById(int categoryId)
    {
        var @event = await eventsService.GetEventByIdAsync(categoryId);
        if (@event == null)
            return NotFound();

        return Ok(@event);
    }

    /// <summary>
    /// Создание нового мероприятия
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<EventDto>> CreateEvent([FromBody] EventCreateDto dto)
    {
        var @event = await eventsService.CreateEventAsync(dto);
        return CreatedAtAction(nameof(GetEventById), new { categoryId = @event.CategoryId }, @event);
    }

    /// <summary>
    /// Обновление мероприятия
    /// </summary>
    [HttpPut("{categoryId}")]
    public async Task<ActionResult<EventDto>> UpdateEvent(int categoryId, [FromBody] EventUpdateDto dto)
    {
        var @event = await eventsService.UpdateEventAsync(categoryId, dto);
        if (@event == null)
            return NotFound();

        return Ok(@event);
    }

    /// <summary>
    /// Удаление мероприятия
    /// </summary>
    [HttpDelete("{categoryId}")]
    public async Task<IActionResult> DeleteEvent(int categoryId)
    {
        var result = await eventsService.DeleteEventAsync(categoryId);
        if (!result)
            return NotFound();

        return NoContent();
    }
}
