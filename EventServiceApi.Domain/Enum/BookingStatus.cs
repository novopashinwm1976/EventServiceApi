namespace EventServiceApi.Domain.Enum;

/// <summary>
/// Статусы бронирования
/// </summary>
public enum BookingStatus
{
    /// <summary>
    /// Бронь создана, ожидает обработки
    /// </summary>
    Pending,

    /// <summary>
    /// Бронь подтверждена
    /// </summary>
    Confirmed,

    /// <summary>
    /// Бронь отклонена
    /// </summary>
    Rejected,
    /// <summary>
    /// Бронь в процессе отмены
    /// </summary>
    Cancelled
}
