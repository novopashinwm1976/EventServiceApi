using EventServiceApi.Application.Interfaces;
using EventServiceApi.Infrastructure.Data;
using EventServiceApi.Domain.Enum;
using EventServiceApi.Domain.Models;

using Microsoft.EntityFrameworkCore;

namespace EventServiceApi.Infrastructure.Repositories;

/// <summary>
/// Реализация репозитория бронирований поверх AppDbContext.
/// </summary>
public class BookingRepository(AppDbContext context) : IBookingRepository
{
    private readonly AppDbContext _context = context;

    /// <inheritdoc />
    public async Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Bookings.FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    /// <inheritdoc />
    public async Task<List<Booking>> GetPendingAsync(CancellationToken ct = default)
    {
        // Без AsNoTracking: сущности должны быть отслеживаемыми,
        // чтобы BookingBackgroundService мог менять статус и сохранять.
        return await _context.Bookings
            .Where(b => b.Status == BookingStatus.Pending)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task AddAsync(Booking entity, CancellationToken ct = default)
    {
        await _context.Bookings.AddAsync(entity, ct);
        await _context.SaveChangesAsync(ct);
    }

    /// <inheritdoc />
    public async Task<int> CountActiveByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        return await _context.Bookings
            .CountAsync(b => b.UserId == userId &&
                (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed), ct);
    }

    /// <inheritdoc/>
    public async Task SaveChangesAsync(CancellationToken ct = default) => await _context.SaveChangesAsync(ct);
}