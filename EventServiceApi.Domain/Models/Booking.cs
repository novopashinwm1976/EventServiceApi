using EventServiceApi.Domain.Enum;

namespace EventServiceApi.Domain.Models;

/// <summary>
/// Класс бронирования
/// </summary>
public class Booking
{
    /// <summary>
    /// Идентификатор бронирования
    /// </summary>
    public Guid Id { get; private set; } = Guid.NewGuid();

    /// <summary>
    /// Идентификатор события, к которому относится бронь
    /// </summary>
    public Guid EventId { get; set; }

    /// <summary>
    /// Идентификатор пользователя-владельца брони
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Статус бронирования
    /// </summary>
    public BookingStatus Status { get; set; }

    /// <summary>
    /// Дата и время создания брони
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Дата и время обработки брони
    /// </summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>
    /// Событие, к которому относится бронь (навигационное свойство EF Core)
    /// </summary>
    public Event? Event { get; set; }

    /// <summary>
    /// Пользователь, владелец брони
    /// </summary>
    public User? User { get; set; }

    /// <summary>
    /// Подтверждает бронь. Устанавливает статус Confirmed и время обработки.
    /// </summary>
    public void Confirm()
    {
        // Защита от повторного подтверждения/отклонения
        if (Status != BookingStatus.Pending)
            throw new InvalidOperationException(
                $"Cannot confirm booking in status {Status}. Only Pending bookings can be confirmed.");

        Status = BookingStatus.Confirmed;
        ProcessedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Отклоняет бронь. Устанавливает статус Rejected и время обработки.
    /// Используется, например, когда событие было удалено или произошла ошибка.
    /// </summary>
    public void Reject()
    {
        if (Status != BookingStatus.Pending)
            throw new InvalidOperationException(
                $"Cannot reject booking in status {Status}. Only Pending bookings can be rejected.");

        Status = BookingStatus.Rejected;
        ProcessedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Отменяет бронь. Защищена от повторной отмены.
    /// </summary>
    public void Cancel()
    {
        if (Status == BookingStatus.Cancelled)
            throw new InvalidOperationException("Бронь уже отменена.");

        if (Status == BookingStatus.Rejected)
            throw new InvalidOperationException("Нельзя отменить отклонённую бронь.");

        Status = BookingStatus.Cancelled;
        ProcessedAt = DateTime.UtcNow;
    }
}