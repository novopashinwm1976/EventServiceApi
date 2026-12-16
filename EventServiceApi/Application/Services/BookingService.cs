using EventServiceApi.Application.Interfaces;
using EventServiceApi.Data.Enum;
using EventServiceApi.Data.Models;

namespace EventServiceApi.Application.Services;

/// <summary>
/// Предоставляет операции для создания и получения бронирований событий.
/// Работа с данными — только через репозитории.
/// </summary>
public class BookingService(
    IBookingRepository bookingRepository,
    IEventRepository eventRepository,
    ILogger<BookingService> logger) : IBookingService
{
    private readonly IBookingRepository _bookingRepository = bookingRepository;
    private readonly IEventRepository _eventRepository = eventRepository;
    private readonly ILogger<BookingService> _logger = logger;

    // Статический lock: защищает от гонок при резервировании мест
    // даже при нескольких экземплярах сервиса в одном процессе.
    private static readonly object _bookingLock = new();

    /// <inheritdoc />
    public Task<Booking> CreateBookingAsync(Guid eventId, CancellationToken ct = default)
    {
        lock (_bookingLock)
        {
            var eventEntity = _eventRepository.GetByIdAsync(eventId, ct).GetAwaiter().GetResult();
            if (eventEntity is null)
                throw new NotFoundException($"Событие с id {eventId} не найдено");

            if (!eventEntity.TryReserveSeats(1))
                throw new NoAvailableSeatsException();

            var booking = new Booking
            {
                EventId = eventId,
                Status = BookingStatus.Pending,
                CreatedAt = DateTime.UtcNow,
                ProcessedAt = null
            };

            _bookingRepository.AddAsync(booking, ct).GetAwaiter().GetResult();
            _bookingRepository.SaveChangesAsync(ct).GetAwaiter().GetResult();

            _logger.LogInformation("Создана бронь {Id}", booking.Id);
            return Task.FromResult(booking);
        }
    }

    /// <inheritdoc />
    public async Task<Booking?> GetBookingByIdAsync(Guid bookingId, CancellationToken ct = default)
    {
        return await _bookingRepository.GetByIdAsync(bookingId, ct);
    }
}