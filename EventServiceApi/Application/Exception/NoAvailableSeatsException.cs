
/// <summary>
/// Выбрасывается, когда нет доступных мест на событие
/// </summary>
public class NoAvailableSeatsException : Exception
{
    /// <summary>
    /// Конструктор для исключения, когда нет доступных мест на событие
    /// </summary>
    public NoAvailableSeatsException()
        : base("Нет доступных мест на данное событие") { }
}