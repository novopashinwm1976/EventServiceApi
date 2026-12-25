namespace EventServiceApi.Domain.Models;

/// <summary>
/// Класс события
/// </summary>
/// <param name="title">Заголовок события</param>
/// <param name="description">Описание события</param>
/// <param name="startAt">Дата и время начала события</param>
/// <param name="endAt">Дата и время окончания события</param>
/// <param name="totalSeats">Общее количество мест</param>
public class Event(string title, string? description, DateTime? startAt, DateTime? endAt, int totalSeats)
{
    private int _availableSeats = totalSeats;

    /// <summary>
    /// Идентификатор события
    /// </summary>
    public Guid Id { get; private set; } = Guid.NewGuid();

    /// <summary>
    /// Заголовок события
    /// </summary>
    public string Title { get; set; } = title;

    /// <summary>
    /// Описание события
    /// </summary>
    public string? Description { get; set; } = description;

    /// <summary>
    /// Дата и время начала события
    /// </summary>
    public DateTime? StartAt { get; set; } = startAt;

    /// <summary>
    /// Дата и время окончания события
    /// </summary>
    public DateTime? EndAt { get; set; } = endAt;

    /// <summary>
    /// общее количество мест на событии
    /// </summary>
    public int TotalSeats { get; set; } = totalSeats;

    /// <summary>
    /// текущее количество свободных мест; при создании равно <see cref="TotalSeats"/>
    /// </summary>
    public int AvailableSeats
    {
        get => _availableSeats;
        private set => _availableSeats = value;
    }

    /// <summary>
    /// Брони, относящиеся к событию (навигационное свойство EF Core)
    /// </summary>
    public ICollection<Booking> Bookings { get; set; } = [];

    /// <summary>
    /// Пытаемся зарезервировать количество мест
    /// </summary>
    /// <param name="count"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentOutOfRangeException"></exception>
    public bool TryReserveSeats(int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (_availableSeats < count) return false;
        _availableSeats -= count; // внутри lock в BookingService
        return true;
    }

    /// <summary>
    /// Освобождает указанное количество мест (например, при отмене брони).
    /// </summary>
    public void ReleaseSeats(int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        _availableSeats = Math.Min(_availableSeats + count, TotalSeats);
    }
}