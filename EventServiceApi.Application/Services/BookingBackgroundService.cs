using EventServiceApi.Application.Interfaces;
using EventServiceApi.Domain.Enum;
using EventServiceApi.Domain.Models;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EventServiceApi.Application.Services;

/// <summary>
/// Фоновый процесс для бронирования. Работает с репозиториями через IServiceScopeFactory,
/// т.к. репозитории зарегистрированы как Scoped.
/// </summary>
public class BookingBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<BookingBackgroundService> logger) : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly ILogger<BookingBackgroundService> _logger = logger;

    private readonly SemaphoreSlim _processingSemaphore = new(1, 1);

    private readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private readonly TimeSpan ProcessingDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Периодически проверяет Pending-брони и переводит их в Confirmed/Rejected.
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using (var scope = _scopeFactory.CreateScope())
            {
                try
                {
                    var bookingRepository = scope.ServiceProvider.GetRequiredService<IBookingRepository>();
                    var eventRepository = scope.ServiceProvider.GetRequiredService<IEventRepository>();

                    var pendingBookings = await bookingRepository.GetPendingAsync(stoppingToken);

                    if (pendingBookings.Count > 0)
                    {
                        var tasks = pendingBookings.Select(booking =>
                            ProcessBookingAsync(booking, bookingRepository, eventRepository, stoppingToken));
                        await Task.WhenAll(tasks);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogCritical(ex, "Критическая ошибка фоновой обработки бронирований. " +
                        "Если ошибка повторяется — проверьте регистрацию зависимостей (IServiceProvider).");
                }
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task ProcessBookingAsync(
        Booking booking,
        IBookingRepository bookingRepository,
        IEventRepository eventRepository,
        CancellationToken stoppingToken)
    {
        try
        {
            // Имитация внешнего вызова — строго до семафора, чтобы задачи шли параллельно.
            await Task.Delay(ProcessingDelay, stoppingToken);

            // Вся работа с DbContext — только внутри семафора.
            await _processingSemaphore.WaitAsync(stoppingToken);
            try
            {
                var eventItem = await eventRepository.GetByIdAsync(booking.EventId, stoppingToken);

                if (eventItem == null)
                {
                    booking.Reject();
                    _logger.LogWarning(
                        "Event {EventId} not found. Booking {BookingId} rejected.",
                        booking.EventId, booking.Id);
                }
                else
                {
                    booking.Confirm();
                    _logger.LogInformation("Booking {BookingId} confirmed.", booking.Id);
                }

                // booking отслеживается (получен через GetPendingAsync) — SaveChanges сохранит статус.
                await bookingRepository.SaveChangesAsync(stoppingToken);
            }
            finally
            {
                _processingSemaphore.Release();
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Processing cancelled for booking {BookingId}.", booking.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing booking {BookingId}. Rejecting.", booking.Id);

            try
            {
                await _processingSemaphore.WaitAsync(stoppingToken);
                try
                {
                    // Если Confirm уже успел проставить Confirmed — не откатываем.
                    if (booking.Status == BookingStatus.Pending)
                    {
                        booking.Reject();

                        var eventItem = await eventRepository.GetByIdAsync(booking.EventId, stoppingToken);
                        eventItem?.ReleaseSeats();

                        await bookingRepository.SaveChangesAsync(stoppingToken);
                    }
                }
                finally
                {
                    _processingSemaphore.Release();
                }
            }
            catch (Exception saveEx)
            {
                _logger.LogError(saveEx,
                    "Failed to persist rejection for booking {BookingId}.", booking.Id);
            }
        }
    }
}