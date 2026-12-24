using EventServiceApi.Application.Interfaces;
using EventServiceApi.Application.DTO;
using EventServiceApi.Domain.Models;

using Microsoft.Extensions.Logging;

namespace EventServiceApi.Application.Services;

/// <summary>
/// Класс CRUD операций событий. Работа с данными — только через IEventRepository.
/// </summary>
public class EventService(IEventRepository eventRepository, ILogger<EventService> logger) : IEventService
{
    private readonly IEventRepository _eventRepository = eventRepository;
    private readonly ILogger<EventService> _logger = logger;

    /// <inheritdoc />
    public async Task<PaginatedResult<Event>> GetAllAsync(EventFilterDto filter)
    {
        return await _eventRepository.GetAllAsync(filter);
    }

    /// <inheritdoc />
    public async Task<Event?> GetAsync(Guid id)
    {
        return await _eventRepository.GetByIdAsync(id);
    }

    /// <inheritdoc />
    public async Task<Event> AddEventAsync(EventDto eventNew)
    {
        Validate(eventNew);

        var entity = new Event(
            eventNew.Title!,
            eventNew.Description,
            eventNew.StartAt,
            eventNew.EndAt,
            eventNew.TotalSeats ?? 0);

        await _eventRepository.AddAsync(entity);
        await _eventRepository.SaveChangesAsync();

        _logger.LogInformation("Создано событие {Id}", entity.Id);
        return entity;
    }

    /// <inheritdoc />
    public async Task<Event?> UpdateEventAsync(Guid id, EventDto eventChange)
    {
        Validate(eventChange);

        var entity = await _eventRepository.GetByIdAsync(id);
        if (entity is null)
        {
            _logger.LogWarning("Событие {Id} не найдено для обновления", id);
            return null;
        }

        entity.Description = eventChange.Description;
        entity.Title = eventChange.Title!;
        entity.StartAt = eventChange.StartAt;
        entity.EndAt = eventChange.EndAt;

        await _eventRepository.SaveChangesAsync();
        return entity;
    }

    /// <inheritdoc />
    public async Task<bool> RemoveEventAsync(Guid id)
    {
        var entity = await _eventRepository.GetByIdAsync(id);
        if (entity is null)
        {
            _logger.LogWarning("Событие {Id} не найдено для удаления", id);
            return false;
        }

        _eventRepository.Remove(entity);
        await _eventRepository.SaveChangesAsync();
        return true;
    }

    private static void Validate(EventDto dto)
    {
        if (dto.StartAt is null)
            throw new ArgumentException("Дата начала мероприятия обязательное поле!");

        if (dto.EndAt is null)
            throw new ArgumentException("Дата окончания мероприятия обязательное поле!");

        if (dto.StartAt >= dto.EndAt)
            throw new ArgumentException("Дата начала не может быть больше или равно дате конца периода события!");

        if (string.IsNullOrEmpty(dto.Title?.Trim()))
            throw new ArgumentException("Заголовок мероприятия - обязательное поле!");
    }
}