namespace EventServiceApi.Domain.Exceptions;

/// <summary>
/// Выбрасывается, когда превышен лимит активных броней
/// </summary>
/// <param name="limit"></param>
public class BookingLimitExceededException(int limit)
    : Exception($"Превышен лимит активных броней: {limit}")
{
    /// <summary>
    /// Число броней
    /// </summary>
    public int Limit { get; } = limit;
}