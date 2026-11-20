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
                    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var pendingBookings = await context.Bookings
                        .Where(b => b.Status == BookingStatus.Pending)
                        .ToListAsync(stoppingToken);

                    if (pendingBookings.Count > 0)
                    {
                        var tasks = pendingBookings.Select(
                            booking => ProcessBookingAsync(booking, context, stoppingToken));
                        await Task.WhenAll(tasks);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Ошибка при обработке бронирований");
                }
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task ProcessBookingAsync(Booking booking, AppDbContext context, CancellationToken stoppingToken)
    {
        try
        {
            // Имитация внешнего вызова — строго до семафора, чтобы задачи шли параллельно.
            await Task.Delay(ProcessingDelay, stoppingToken);

            // Вся работа с DbContext — только внутри семафора.
            await _processingSemaphore.WaitAsync(stoppingToken);
            try
            {
                var eventItem = await context.Events
                    .FirstOrDefaultAsync(x => x.Id == booking.EventId, stoppingToken);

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

                context.Bookings.Update(booking);
                await context.SaveChangesAsync(stoppingToken); // ← сохранение в обеих ветках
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

            // Отклоняем бронь и возвращаем место — тоже под семафором + обязательно сохраняем.
            try
            {
                await _processingSemaphore.WaitAsync(stoppingToken);
                try
                {
                    // Если Confirm уже успел проставить Confirmed — не откатываем.
                    if (booking.Status == BookingStatus.Pending)
                    {
                        booking.Reject();

                        var eventItem = await context.Events
                            .FirstOrDefaultAsync(x => x.Id == booking.EventId, stoppingToken);
                        eventItem?.ReleaseSeats();

                        context.Bookings.Update(booking);
                        await context.SaveChangesAsync(stoppingToken);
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