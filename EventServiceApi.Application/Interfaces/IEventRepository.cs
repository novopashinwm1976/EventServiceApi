using EventServiceApi.Application.DTO;
using EventServiceApi.Domain.Models;

namespace EventServiceApi.Application.Interfaces;

/// <summary>
/// Интерфейс репозитория событий. Инкапсулирует всю работу с DbContext для сущности Event.
/// </summary>
public interface IEventRepository
{
    /// <summary>Получить событие по Id (отслеживаемое).</summary>
    Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Получить страницу событий с фильтрацией и пагинацией.</summary>
    Task<PaginatedResult<Event>> GetAllAsync(EventFilterDto filter, CancellationToken ct = default);

    /// <summary>Добавить событие (без сохранения).</summary>
    Task AddAsync(Event entity, CancellationToken ct = default);

    /// <summary>Пометить событие на удаление (без сохранения).</summary>
    void Remove(Event entity);

    /// <summary>Сохранить изменения.</summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}