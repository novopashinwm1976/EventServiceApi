using EventServiceApi.Application.Interfaces;
using EventServiceApi.Application.Services;
using EventServiceApi.Infrastructure.Data;
using EventServiceApi.Domain.Enum;
using EventServiceApi.Domain.Models;
using EventServiceApi.Infrastructure.Repositories;
using EventServiceApi.Tests.TestHelpers;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace EventServiceApi.Tests;

public class BookingServiceTests
{
    // ---------- helpers ----------

    private static Event SeedEvent(AppDbContext context, int totalSeats = 10)
    {
        var ev = new Event("Test Event", "", DateTime.UtcNow.AddHours(1), DateTime.UtcNow.AddHours(2), totalSeats);
        context.Events.Add(ev);
        context.SaveChanges();
        return ev;
    }

    /// <summary>
    /// Создаёт BookingService с изолированными in-memory хранилищами.
    /// Если event передан — он кладётся в EventStore.
    /// </summary>
    private static Event CreateTestEvent(int totalSeats = 10)
    {
        return new Event("Test Event", "", DateTime.UtcNow.AddHours(1),DateTime.UtcNow.AddHours(2), totalSeats);
    }

    // <summary>
    /// Создаёт BookingService с изолированными in-memory хранилищами.
    /// Если event передан — он кладётся в EventStore.
    /// </summary>
    private static BookingService CreateBookingService(Event? eventItem = null)
    {
        var (service, context) = BookingServiceFactory.Create();

        if (eventItem != null)
        {
            context.Events.Add(eventItem);
            context.SaveChanges();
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

        Assert.All([b1, b2, b3], b =>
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
        await Assert.ThrowsAsync<NotFoundException>(() => service.CreateBookingAsync(Guid.NewGuid(), default));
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
        await Assert.ThrowsAsync<NotFoundException>(() => service.CreateBookingAsync(deletedId, default));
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
        var eventItem = CreateTestEvent(totalSeats: 5);
        var service = CreateBookingService(eventItem);

        await service.CreateBookingAsync(eventItem.Id, default);

        Assert.Equal(4, eventItem.AvailableSeats);
    }

    [Fact]
    public async Task CreateBooking_WhenNoSeats_ThrowsNoAvailableSeatsException()
    {
        var eventItem = CreateTestEvent(totalSeats: 1);
        var service = CreateBookingService(eventItem);

        await service.CreateBookingAsync(eventItem.Id, default); // Занимаем единственное место

        await Assert.ThrowsAsync<NoAvailableSeatsException>(() =>
            service.CreateBookingAsync(eventItem.Id, default));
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
        var eventItem = CreateTestEvent(totalSeats: 1);
        eventItem.TryReserveSeats(); // Занимаем место

        var booking = new Booking() { EventId = Guid.NewGuid(), Status = BookingStatus.Pending, CreatedAt = DateTime.UtcNow };
        booking.Reject();
        eventItem.ReleaseSeats(); // Возвращаем место

        Assert.Equal(1, eventItem.AvailableSeats);
        Assert.True(eventItem.TryReserveSeats()); // Можно снова забронировать
    }

    [Fact]
    public async Task ConcurrentBookings_DoNotOverbook()
    {
        var eventItem = CreateTestEvent(totalSeats: 5);
        var service = CreateBookingService(eventItem);

        var tasks = Enumerable.Range(0, 20)
            .Select(_ => Task.Run(() => service.CreateBookingAsync(eventItem.Id, default)))
            .ToArray();

        var results = await Task.WhenAll(tasks.Select(RunAsync));

        var successCount = results.Count(r => r.Success);
        var conflictCount = results.Count(r => r.Exception is NoAvailableSeatsException);

        Assert.Equal(5, successCount);
        Assert.Equal(15, conflictCount);
        Assert.Equal(0, eventItem.AvailableSeats);
    }

    static async Task<(bool Success, Exception? Exception)> RunAsync(Task t)
    {
        try
        {
            await t;
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex);
        }
    }

    [Fact]
    public async Task ConcurrentBookings_ProduceUniqueIds()
    {
        var eventItem = CreateTestEvent(totalSeats: 10);
        var service = CreateBookingService(eventItem);

        var tasks = Enumerable.Range(0, 10)
            .Select(_ => Task.Run(() => service.CreateBookingAsync(eventItem.Id, default)))
            .ToArray();

        var bookings = await Task.WhenAll(tasks);
        var uniqueIds = bookings.Select(b => b.Id).Distinct().Count();

        Assert.Equal(10, uniqueIds);
    }

    [Fact]
    public async Task ConcurrentBookings_WithSeparateServiceInstances_DoNotOverbook()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var seedContext = new AppDbContext(options);
        var @event = new Event("Test", "", DateTime.UtcNow, DateTime.UtcNow.AddHours(1), 5);
        seedContext.Events.Add(@event);
        await seedContext.SaveChangesAsync();

        var tasks = Enumerable.Range(0, 20).Select(async _ =>
        {
            await using var context = new AppDbContext(options);
            var service = new BookingService(
            new BookingRepository(context),
            new EventRepository(context, NullLogger<EventRepository>.Instance),
            NullLogger<BookingService>.Instance);
            try { await service.CreateBookingAsync(@event.Id); return true; }
            catch (NoAvailableSeatsException) { return false; }
        }).ToArray();

        var results = await Task.WhenAll(tasks);
        Assert.Equal(5, results.Count(r => r));
        Assert.Equal(15, results.Count(r => !r));
    }

    [Fact]
    public async Task MultiplePendingBookings_AreAllConfirmedInOnePass()
    {
        // Arrange
        var dbName = $"BookingBackgroundServiceTest_{Guid.NewGuid()}";

        var services = new ServiceCollection();
        services.AddLogging();  
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IEventRepository, EventRepository>();
        await using var provider = services.BuildServiceProvider();

        const int bookingsCount = 5;

        using (var scope = provider.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var eventItem = new Event(
                "Test Event",
                "Description",
                DateTime.UtcNow.AddDays(1),
                DateTime.UtcNow.AddDays(2),
                totalSeats: 10);
            context.Events.Add(eventItem);
            await context.SaveChangesAsync();

            var pending = Enumerable.Range(0, bookingsCount)
                .Select(_ => new Booking
                {
                    EventId = eventItem.Id,
                    Status = BookingStatus.Pending,
                    CreatedAt = DateTime.UtcNow
                })
                .ToList();

            context.Bookings.AddRange(pending);
            await context.SaveChangesAsync();
        }

        var service = new BookingBackgroundService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<BookingBackgroundService>.Instance);

        // Act
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await service.StartAsync(cts.Token);

        // Ждём, пока все Pending не будут обработаны (с запасом).
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(200);

            using var checkScope = provider.CreateScope();
            var checkContext = checkScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var anyPending = await checkContext.Bookings
                .AnyAsync(b => b.Status == BookingStatus.Pending);
            if (!anyPending) break;
        }

        await service.StopAsync(CancellationToken.None);

        // Assert
        using (var scope = provider.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var bookings = await context.Bookings.ToListAsync();

            Assert.Equal(bookingsCount, bookings.Count);
            Assert.All(bookings, b => Assert.Equal(BookingStatus.Confirmed, b.Status));
            Assert.DoesNotContain(bookings, b => b.Status == BookingStatus.Pending);
            Assert.All(bookings, b => Assert.NotNull(b.ProcessedAt));
        }
    }
}