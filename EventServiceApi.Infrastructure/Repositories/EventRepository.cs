using EventServiceApi.Application.Interfaces;
using EventServiceApi.Infrastructure.Data;
using EventServiceApi.Application.DTO;
using EventServiceApi.Domain.Models;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventServiceApi.Infrastructure.Repositories;

/// <summary>
/// Реализация репозитория событий поверх AppDbContext.
/// </summary>
public class EventRepository(AppDbContext context, ILogger<EventRepository> logger) : IEventRepository
{
    private readonly AppDbContext _context = context;
    private readonly ILogger<EventRepository> _logger = logger;

    /// <inheritdoc />
    public async Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        // Без AsNoTracking: сущность должна быть отслеживаемой,
        // чтобы изменения (например, резерв мест) сохранялись через SaveChangesAsync.
        return await _context.Events.FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    /// <inheritdoc />
    public async Task<PaginatedResult<Event>> GetAllAsync(EventFilterDto filter, CancellationToken ct = default)
    {
        IQueryable<Event> query = _context.Events.AsNoTracking();

        // Фильтр по названию: регистронезависимый, частичное совпадение
        if (!string.IsNullOrWhiteSpace(filter.Title))
        {
            var title = filter.Title.Trim().ToLower();
            query = query.Where(e => e.Title.ToLower().Contains(title));
        }

        // Фильтр: событие начинается не раньше указанной даты
        if (filter.From is not null)
        {
            query = query.Where(e => e.StartAt != null && e.StartAt >= filter.From);
        }

        // Фильтр: событие заканчивается не позже указанной даты
        if (filter.To is not null)
        {
            query = query.Where(e => e.EndAt != null && e.EndAt <= filter.To);
        }

        var totalCount = await query.CountAsync(ct);

        // Сортировка обязательна перед Skip/Take — иначе страницы нестабильны
        var items = await query
            .OrderBy(e => e.StartAt)
            .ThenBy(e => e.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(ct);

        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)filter.PageSize);

        _logger.LogInformation(
            "Постраничная выборка: Page={Page}, PageSize={PageSize}, TotalCount={TotalCount}, TotalPages={TotalPages}",
            filter.Page, filter.PageSize, totalCount, totalPages);

        return new PaginatedResult<Event>
        {
            TotalCount = totalCount,
            Items = items,
            Page = filter.Page,
            PageSize = filter.PageSize,
            TotalPages = totalPages
        };
    }

    /// <inheritdoc />
    public async Task AddAsync(Event entity, CancellationToken ct = default)
    {
        await _context.Events.AddAsync(entity, ct);
    }

    /// <inheritdoc />
    public void Remove(Event entity)
    {
        _context.Events.Remove(entity);
    }

    /// <inheritdoc />
    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        await _context.SaveChangesAsync(ct);
    }
}