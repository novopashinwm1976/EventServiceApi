using EventServiceApi.Application.Services;
using EventServiceApi.Data;
using EventServiceApi.Data.Enum;
using EventServiceApi.Data.Models;
using EventServiceApi.Tests.TestHelpers;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EventServiceApi.Tests;

public class BookingServiceTests
{
    // ---------- helpers ----------

    private static Event SeedEvent(AppDbContext context)
    {
        var ev = new Event("Test Event", "", DateTime.UtcNow.AddHours(1), DateTime.UtcNow.AddHours(2));
        context.Events.Add(ev);
        context.SaveChanges();
        return ev;
    }

    private Event CreateTestEvent(int totalSeats = 10)
    {
        return new Event("Test Event", "", DateTime.UtcNow.AddHours(1),DateTime.UtcNow.AddHours(2), totalSeats);
    }

    // <summary>
    /// Создаёт BookingService с изолированными in-memory хранилищами.
    /// Если event передан — он кладётся в EventStore.
    /// </summary>
    private BookingService CreateBookingService(Event? eventItem = null)
    {
        var (service, context) = BookingServiceFactory.Create();

        if (eventItem != null)
        {
            context.Events.Add(eventItem);
        }

        return service;
    }

    // ============================================================
    //  УСПЕШНЫЕ СЦЕНАРИИ
    // ============================================================

    [Fact]
    public async Task CreateBookingAsync_ExistingEvent_ReturnsBookingWithPendingStatus()
    {
        // Arrange
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);

        // Act
        var booking = await service.CreateBookingAsync(ev.Id);

        // Assert
        Assert.NotNull(booking);
        Assert.NotEqual(Guid.Empty, booking.Id);
        Assert.Equal(ev.Id, booking.EventId);
        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.NotEqual(default, booking.CreatedAt);

        // Проверяем, что запись действительно попала в БД
        var saved = await context.Bookings.FindAsync(booking.Id);
        Assert.NotNull(saved);
        Assert.Equal(BookingStatus.Pending, saved!.Status);
    }

    [Fact]
    public async Task CreateBookingAsync_MultipleBookingsForSameEvent_AllHaveUniqueIds()
    {
        // Arrange
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);

        // Act
        var b1 = await service.CreateBookingAsync(ev.Id);
        var b2 = await service.CreateBookingAsync(ev.Id);
        var b3 = await service.CreateBookingAsync(ev.Id);

        // Assert
        var ids = new[] { b1?.Id, b2?.Id, b3?.Id };
        Assert.Equal(3, ids.Distinct().Count());

        Assert.All(new[] { b1, b2, b3 }, b =>
        {
            Assert.Equal(ev.Id, b?.EventId);
            Assert.Equal(BookingStatus.Pending, b?.Status);
        });

        Assert.Equal(3, await context.Bookings.CountAsync<Booking>(x => x.EventId == ev.Id));
    }

    [Fact]
    public async Task GetBookingByIdAsync_ExistingBooking_ReturnsCorrectInfo()
    {
        // Arrange
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);
        var created = await service.CreateBookingAsync(ev.Id);

        // Act
        var fetched = await service.GetBookingByIdAsync(created?.Id ?? Guid.NewGuid());

        // Assert
        Assert.NotNull(fetched);
        Assert.Equal(created?.Id, fetched!.Id);
        Assert.Equal(created?.EventId, fetched.EventId);
        Assert.Equal(created?.Status, fetched.Status);
        Assert.Equal(created?.CreatedAt, fetched.CreatedAt);
    }

    [Fact]
    public async Task GetBookingByIdAsync_AfterStatusChange_ReflectsNewStatus()
    {
        // Arrange
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);
        var created = await service.CreateBookingAsync(ev.Id);

        // Меняем статус в БД так же, как это делает BookingBackgroundService
        var entity = await context.Bookings.FindAsync(created?.Id ?? Guid.NewGuid());
        Assert.NotNull(entity);

        entity!.Status = BookingStatus.Confirmed;
        entity.ProcessedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();

        // Act + Assert (Confirmed)
        var afterConfirm = await service.GetBookingByIdAsync(created?.Id ?? Guid.NewGuid());
        Assert.NotNull(afterConfirm);
        Assert.Equal(BookingStatus.Confirmed, afterConfirm!.Status);
        Assert.NotNull(afterConfirm.ProcessedAt);

        // Меняем на Rejected
        entity.Status = BookingStatus.Rejected;
        entity.ProcessedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();

        // Act + Assert (Rejected)
        var afterReject = await service.GetBookingByIdAsync(created?.Id ?? Guid.NewGuid());
        Assert.NotNull(afterReject);
        Assert.Equal(BookingStatus.Rejected, afterReject!.Status);
    }

    // ============================================================
    //  НЕУСПЕШНЫЕ СЦЕНАРИИ
    // ============================================================

    [Fact]
    public async Task CreateBookingAsync_NonExistingEvent_Throws()
    {
        // Arrange
        var (service, _) = BookingServiceFactory.Create();
        var unknownEventId = Guid.NewGuid();

        var result = await service.CreateBookingAsync(unknownEventId);
        Assert.Null(result);
    }

    [Fact]
    public async Task CreateBookingAsync_DeletedEvent_Throws()
    {
        // Arrange
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);
        var deletedId = ev.Id;

        context.Events.Remove(ev);
        await context.SaveChangesAsync();

        var result = await service.CreateBookingAsync(deletedId);
        Assert.Null(result);

        // Дополнительно убеждаемся, что бронь не создана
        Assert.Equal(0, await context.Bookings.CountAsync<Booking>());
    }

    [Fact]
    public async Task GetBookingByIdAsync_NonExistingId_ReturnsNull()
    {
        var (service, _) = BookingServiceFactory.Create();
        var result = await service.GetBookingByIdAsync(Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task CreateBooking_DecreasesAvailableSeats()
    {
        var @event = CreateTestEvent(totalSeats: 5);
        var service = CreateBookingService(@event);

        await service.CreateBookingAsync(@event.Id, default);

        Assert.Equal(4, @event.AvailableSeats);
    }

    [Fact]
    public async Task CreateBooking_WhenNoSeats_ThrowsNoAvailableSeatsException()
    {
        var @event = CreateTestEvent(totalSeats: 1);
        var service = CreateBookingService(@event);

        await service.CreateBookingAsync(@event.Id, default); // Занимаем единственное место

        await Assert.ThrowsAsync<NoAvailableSeatsException>(() =>
            service.CreateBookingAsync(@event.Id, default));
    }

    [Fact]
    public async Task CreateBooking_ForNonExistentEvent_ThrowsNotFoundException()
    {
        var service = CreateBookingService(null); // Пустое хранилище

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CreateBookingAsync(Guid.NewGuid(), default));
    }

    [Fact]
    public void Booking_Confirm_SetsStatusAndProcessedAt()
    {
        var booking = new Booking() { EventId = Guid.NewGuid(), Status = BookingStatus.Pending, CreatedAt = DateTime.UtcNow };

        booking.Confirm();

        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.NotNull(booking.ProcessedAt);
    }

    [Fact]
    public void Booking_Reject_ThenReleaseSeats_RestoresAvailability()
    {
        var @event = CreateTestEvent(totalSeats: 1);
        @event.TryReserveSeats(); // Занимаем место

        var booking = new Booking() { EventId = Guid.NewGuid(), Status = BookingStatus.Pending, CreatedAt = DateTime.UtcNow };
        booking.Reject();
        @event.ReleaseSeats(); // Возвращаем место

        Assert.Equal(1, @event.AvailableSeats);
        Assert.True(@event.TryReserveSeats()); // Можно снова забронировать
    }

    [Fact]
    public async Task ConcurrentBookings_DoNotOverbook()
    {
        var @event = CreateTestEvent(totalSeats: 5);
        var service = CreateBookingService(@event);

        var tasks = Enumerable.Range(0, 20)
            .Select(_ => Task.Run(() => service.CreateBookingAsync(@event.Id, default)))
            .ToArray();

        var results = await Task.WhenAll(tasks.Select(async t =>
        {
            try { await t; return (Success: true, Exception: (Exception)null); }
            catch (Exception ex) { return (Success: false, Exception: ex); }
        }));

        var successCount = results.Count(r => r.Success);
        var conflictCount = results.Count(r => r.Exception is NoAvailableSeatsException);

        Assert.Equal(5, successCount);
        Assert.Equal(15, conflictCount);
        Assert.Equal(0, @event.AvailableSeats);
    }

    [Fact]
    public async Task ConcurrentBookings_ProduceUniqueIds()
    {
        var @event = CreateTestEvent(totalSeats: 10);
        var service = CreateBookingService(@event);

        var tasks = Enumerable.Range(0, 10)
            .Select(_ => service.CreateBookingAsync(@event.Id, default))
            .ToArray();

        var bookings = await Task.WhenAll(tasks);
        var uniqueIds = bookings.Select(b => b.Id).Distinct().Count();

        Assert.Equal(10, uniqueIds);
    }
}