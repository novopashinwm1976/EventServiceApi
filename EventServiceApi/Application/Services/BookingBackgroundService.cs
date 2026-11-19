using EventServiceApi.Data;
using EventServiceApi.Data.Enum;
using EventServiceApi.Data.Models;

using Microsoft.EntityFrameworkCore;

namespace EventServiceApi.Application.Services;

/// <summary>
/// Фоновый процесс для бронирования
/// </summary>
/// <param name="scopeFactory">фабричный метод вызова scoped процедур</param>
/// <param name="logger">Логгер</param>
public class BookingBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<BookingBackgroundService> logger) : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly ILogger<BookingBackgroundService> _logger = logger;

    private readonly SemaphoreSlim _processingSemaphore = new(1, 1);

    private DbSet<Event>? _eventStore;
    private DbSet<Booking>? _bookingStore;

    private readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Выполняет фоновую задачу, которая периодически проверяет наличие бронирований со статусом Pending и обновляет их статус на Confirmed.
    /// </summary>
    /// <param name="stoppingToken">Токен отмены</param>
    /// <returns></returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {

        while (!stoppingToken.IsCancellationRequested)
        {
            using (var scope = _scopeFactory.CreateScope())
            {
                try
                {
                    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    _bookingStore = context.Bookings;
                    _eventStore = context.Events;
                    var pendingBookings = await _bookingStore.Where(b => b.Status == BookingStatus.Pending).ToListAsync(stoppingToken);

                    if (pendingBookings.Count > 0)
                    {
                        // Параллельный запуск обработки всех заявок
                        var tasks = pendingBookings.Select(booking => ProcessBookingAsync(booking, context, stoppingToken));
                        await Task.WhenAll(tasks);
                    }

                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break; // Выходим из цикла, если задача была отменена
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Ошибка при обработке бронирований");
                }
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task ProcessBookingAsync(Booking booking, AppDbContext context,  CancellationToken stoppingToken)
    {
        try
        {
            // Имитация внешнего вызова (выполняется параллельно, до захвата семафора)
            await Task.Delay(1000, stoppingToken);

            // Проверяем существование события (можно без блокировки, так как только читаем)
            var eventItem = _eventStore?.FirstOrDefault(x => x.Id == booking.EventId);

            if (eventItem == null)
            {
                // Событие удалено — отклоняем бронь
                booking.Reject();
                _logger.LogWarning("Event {EventId} not found. Booking {BookingId} rejected.", booking.EventId, booking.Id);
            }
            else
            {
                // Захватываем семафор перед изменением состояния
                await _processingSemaphore.WaitAsync(stoppingToken);
                try
                {
                    booking.Confirm();
                    _bookingStore?.Update(booking);
                    await context.SaveChangesAsync(stoppingToken);
                    _logger.LogInformation("Booking {BookingId} confirmed.", booking.Id);
                }
                finally
                {
                    _processingSemaphore.Release();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Корректно обрабатываем отмену
            _logger.LogInformation("Processing cancelled for booking {BookingId}.", booking.Id);
        }
        catch (Exception ex)
        {
            // Неожиданная ошибка — отклоняем бронь и возвращаем место
            _logger.LogError(ex, "Error processing booking {BookingId}. Rejecting.", booking.Id);

            booking.Reject();

            // Возвращаем место в пул
            var eventItem = _eventStore?.FirstOrDefault(x => x.Id == booking.EventId);
            if (eventItem != null)
            {
                eventItem.ReleaseSeats();
                _eventStore?.Update(eventItem);
            }

            _bookingStore?.Update(booking);
        }
    }


}