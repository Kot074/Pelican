using Pelican.VectorMySQLProxy.DTOs;

namespace Pelican.VectorMySQLProxy.Services.EventsService;

/// <summary>
/// Сервис для работы с мероприятиями
/// </summary>
public interface IEventsService
{
    Task<List<EventDto>> GetEventsAsync();
    Task<EventDto?> GetEventByIdAsync(int id);
    Task<EventDto> CreateEventAsync(EventCreateDto dto);
    Task<EventDto?> UpdateEventAsync(int id, EventUpdateDto dto);
    Task<bool> DeleteEventAsync(int id);
}
