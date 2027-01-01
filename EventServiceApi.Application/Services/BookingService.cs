using EventServiceApi.Application.Interfaces;
using EventServiceApi.Domain.Enum;
using EventServiceApi.Domain.Exceptions;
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

    /// <summary>
    /// Число активных бронирований на пользователя
    /// </summary>
    public const int MaxActiveBookingsPerUser = 100;
    
    // Статический lock: защищает от гонок при резервировании мест
    // даже при нескольких экземплярах сервиса в одном процессе.
    private static readonly SemaphoreSlim _bookingSemaphore = new(1, 1);

    /// <inheritdoc />
    public async Task<Booking> CreateBookingAsync(Guid eventId, Guid userId, CancellationToken ct = default)
    {
        await _bookingSemaphore.WaitAsync(ct);
        try
        {
            var eventEntity = await _eventRepository.GetByIdAsync(eventId, ct)
                            ?? throw new NotFoundException($"Событие с id {eventId} не найдено");

            if (eventEntity.StartAt.HasValue && eventEntity.StartAt.Value <= DateTime.UtcNow)
                throw new EventAlreadyStartedException(eventId);

            var activeCount = await _bookingRepository.CountActiveByUserIdAsync(userId, ct);
            if (activeCount >= MaxActiveBookingsPerUser)
                throw new BookingLimitExceededException(MaxActiveBookingsPerUser);

            if (!eventEntity.TryReserveSeats(1))
                throw new NoAvailableSeatsException();

            var booking = new Booking
            {
                EventId = eventId,
                UserId = userId,
                Status = BookingStatus.Pending,
                CreatedAt = DateTime.UtcNow,
                ProcessedAt = null
            };

            await _bookingRepository.AddAsync(booking, ct);

            _logger.LogInformation("Создана бронь {Id} для пользователя {UserId}", booking.Id, userId);
            return booking;
        }
        finally
        {
            _bookingSemaphore.Release();
        }
    }

    /// <inheritdoc />
    public async Task<Booking?> GetBookingByIdAsync(Guid bookingId, CancellationToken ct = default)
        => await _bookingRepository.GetByIdAsync(bookingId, ct);

    /// <inheritdoc/>
    public async Task CancelBookingAsync(Guid bookingId, Guid userId, bool isAdmin, CancellationToken ct = default)
    {
        await _bookingSemaphore.WaitAsync(ct);
        try
        {
            var booking = await _bookingRepository.GetByIdAsync(bookingId, ct)
                ?? throw new NotFoundException($"Бронирование с id {bookingId} не найдено");

            if (!isAdmin && booking.UserId != userId)
                throw new ForbiddenException("Отмена чужой брони запрещена");

            booking.Cancel();

            var eventEntity = await _eventRepository.GetByIdAsync(booking.EventId, ct);
            eventEntity?.ReleaseSeats();

            await _bookingRepository.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Бронь {BookingId} отменена (userId={UserId}, isAdmin={IsAdmin})",
                bookingId, userId, isAdmin);
        }
        finally
        {
            _bookingSemaphore.Release();
        }
    }
}