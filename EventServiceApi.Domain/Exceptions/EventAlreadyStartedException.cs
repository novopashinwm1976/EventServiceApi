namespace EventServiceApi.Domain.Exceptions;

/// <summary>
/// Выбрасывается, когда событие продолжается и еще нельзя бронировать
/// </summary>
/// <param name="eventId">Id события</param>
public class EventAlreadyStartedException(Guid eventId)
    : Exception($"Событие {eventId} уже началось, бронирование невозможно")
{
    /// <summary>
    /// Id события
    /// </summary>
    public Guid EventId { get; } = eventId;
}