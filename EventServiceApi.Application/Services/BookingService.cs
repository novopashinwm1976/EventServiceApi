using EventServiceApi.Application.Interfaces;
using EventServiceApi.Domain.Enum;
using EventServiceApi.Domain.Models;

using Microsoft.Extensions.Logging;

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
    private static readonly SemaphoreSlim _bookingSemaphore = new(1, 1);

    /// <inheritdoc />
    public async Task<Booking> CreateBookingAsync(Guid eventId, CancellationToken ct = default)
    {
        await _bookingSemaphore.WaitAsync(ct);
        try
        {
            var eventEntity = await _eventRepository.GetByIdAsync(eventId, ct) ?? throw new NotFoundException($"Событие с id {eventId} не найдено");
            if (!eventEntity.TryReserveSeats(1))
                throw new NoAvailableSeatsException();

            var booking = new Booking
            {
                EventId = eventId,
                Status = BookingStatus.Pending,
                CreatedAt = DateTime.UtcNow,
                ProcessedAt = null
            };

            await _bookingRepository.AddAsync(booking, ct);
            await _bookingRepository.SaveChangesAsync(ct);

            _logger.LogInformation("Создана бронь {Id}", booking.Id);
            return booking;
        }
        finally
        {
            _bookingSemaphore.Release();
        }
    }

    /// <inheritdoc />
    public async Task<Booking?> GetBookingByIdAsync(Guid bookingId, CancellationToken ct = default)
    {
        return await _bookingRepository.GetByIdAsync(bookingId, ct);
    }
}