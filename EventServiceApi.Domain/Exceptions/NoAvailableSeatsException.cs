namespace EventServiceApi.Domain.Exceptions;

/// <summary>
/// Выбрасывается, когда нет доступных мест на событие
/// </summary>
public class NoAvailableSeatsException() : Exception("Нет доступных мест на данное событие") { }