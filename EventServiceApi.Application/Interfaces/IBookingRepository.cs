using EventServiceApi.Domain.Models;

namespace EventServiceApi.Application.Interfaces;

/// <summary>
/// Интерфейс репозитория бронирований. Инкапсулирует всю работу с DbContext для сущности Booking.
/// </summary>
public interface IBookingRepository
{
    /// <summary>Получить бронирование по Id.</summary>
    Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Получить все бронирования в статусе Pending (отслеживаемые).</summary>
    Task<List<Booking>> GetPendingAsync(CancellationToken ct = default);

    /// <summary>Добавить бронирование (без сохранения).</summary>
    Task AddAsync(Booking entity, CancellationToken ct = default);

    /// <summary>Количество активных (Pending + Confirmed) броней пользователя.</summary>
    Task<int> CountActiveByUserIdAsync(Guid userId, CancellationToken ct = default);

    /// <summary> Сохранить изменения в базе данных </summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}