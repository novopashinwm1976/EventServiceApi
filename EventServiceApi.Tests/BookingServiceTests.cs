using EventServiceApi.Application.Interfaces;
using EventServiceApi.Application.Services;
using EventServiceApi.Domain.Enum;
using EventServiceApi.Domain.Exceptions;
using EventServiceApi.Domain.Models;
using EventServiceApi.Infrastructure.Data;
using EventServiceApi.Infrastructure.Repositories;
using EventServiceApi.Tests.TestHelpers;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace EventServiceApi.Tests;

public class BookingServiceTests
{
    private static readonly Guid TestUserId = Guid.NewGuid();

    private static Event SeedEvent(AppDbContext context, int totalSeats = 10, DateTime? startAt = null)
    {
        var ev = new Event(
            "Test Event", "",
            startAt ?? DateTime.UtcNow.AddHours(1),
            (startAt ?? DateTime.UtcNow.AddHours(1)).AddHours(1),
            totalSeats);
        context.Events.Add(ev);
        context.SaveChanges();
        return ev;
    }

    private static Event CreateTestEvent(int totalSeats = 10, DateTime? startAt = null)
    {
        var start = startAt ?? DateTime.UtcNow.AddHours(1);
        return new Event("Test Event", "", start, start.AddHours(1), totalSeats);
    }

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

    // ---------- успешные сценарии ----------

    [Fact]
    public async Task CreateBookingAsync_ExistingEvent_ReturnsBookingWithPendingStatus()
    {
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);

        var booking = await service.CreateBookingAsync(ev.Id, TestUserId);

        Assert.NotNull(booking);
        Assert.NotEqual(Guid.Empty, booking.Id);
        Assert.Equal(ev.Id, booking.EventId);
        Assert.Equal(TestUserId, booking.UserId);
        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.NotEqual(default, booking.CreatedAt);

        var saved = await context.Bookings.FindAsync(booking.Id);
        Assert.NotNull(saved);
        Assert.Equal(BookingStatus.Pending, saved!.Status);
    }

    [Fact]
    public async Task CreateBookingAsync_MultipleBookings_AllHaveUniqueIds()
    {
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);

        var b1 = await service.CreateBookingAsync(ev.Id, TestUserId);
        var b2 = await service.CreateBookingAsync(ev.Id, TestUserId);
        var b3 = await service.CreateBookingAsync(ev.Id, TestUserId);

        Assert.Equal(3, new[] { b1.Id, b2.Id, b3.Id }.Distinct().Count());
        Assert.Equal(3, await context.Bookings.CountAsync(x => x.EventId == ev.Id));
    }

    [Fact]
    public async Task GetBookingByIdAsync_ExistingBooking_ReturnsCorrectInfo()
    {
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);
        var created = await service.CreateBookingAsync(ev.Id, TestUserId);

        var fetched = await service.GetBookingByIdAsync(created.Id);

        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched!.Id);
        Assert.Equal(created.UserId, fetched.UserId);
        Assert.Equal(created.Status, fetched.Status);
    }

    [Fact]
    public async Task GetBookingByIdAsync_NonExistingId_ReturnsNull()
    {
        var (service, _) = BookingServiceFactory.Create();
        Assert.Null(await service.GetBookingByIdAsync(Guid.NewGuid()));
    }

    // ---------- новые доменные правила ----------

    [Fact]
    public async Task CreateBookingAsync_PastEvent_ThrowsEventAlreadyStartedException()
    {
        var (service, context) = BookingServiceFactory.Create();
        var past = SeedEvent(context, startAt: DateTime.UtcNow.AddHours(-1));

        await Assert.ThrowsAsync<EventAlreadyStartedException>(
            () => service.CreateBookingAsync(past.Id, TestUserId));
    }

    [Fact]
    public async Task CreateBookingAsync_LimitReached_ThrowsBookingLimitExceededException()
    {
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context, totalSeats: 100);

        for (int i = 0; i < BookingService.MaxActiveBookingsPerUser; i++)
            await service.CreateBookingAsync(ev.Id, TestUserId);

        var ex = await Assert.ThrowsAsync<BookingLimitExceededException>(
            () => service.CreateBookingAsync(ev.Id, TestUserId));

        Assert.Equal(BookingService.MaxActiveBookingsPerUser, ex.Limit);
    }

    [Fact]
    public async Task CreateBookingAsync_Limits_AreIndependentPerUser()
    {
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context, totalSeats: 50);
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();

        Assert.Equal(10, BookingService.MaxActiveBookingsPerUser);

        for (int i = 0; i < 10; i++)
            await service.CreateBookingAsync(ev.Id, userA);

        // userB не затронут лимитом userA
        var booking = await service.CreateBookingAsync(ev.Id, userB);
        Assert.Equal(userB, booking.UserId);
    }

    [Fact]
    public async Task CancelBookingAsync_Owner_CancelsAndReleasesSeat()
    {
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context, totalSeats: 5);
        var booking = await service.CreateBookingAsync(ev.Id, TestUserId);

        Assert.Equal(4, ev.AvailableSeats);

        await service.CancelBookingAsync(booking.Id, TestUserId, isAdmin: false);

        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(5, ev.AvailableSeats);
    }

    [Fact]
    public async Task CancelBookingAsync_OtherUser_ThrowsForbiddenException()
    {
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);
        var booking = await service.CreateBookingAsync(ev.Id, TestUserId);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => service.CancelBookingAsync(booking.Id, Guid.NewGuid(), isAdmin: false));
    }

    [Fact]
    public async Task CancelBookingAsync_Admin_CanCancelForeignBooking()
    {
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);
        var booking = await service.CreateBookingAsync(ev.Id, TestUserId);

        await service.CancelBookingAsync(booking.Id, Guid.NewGuid(), isAdmin: true);

        Assert.Equal(BookingStatus.Cancelled, booking.Status);
    }

    [Fact]
    public async Task CancelBookingAsync_DoubleCancel_ThrowsInvalidOperationException()
    {
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);
        var booking = await service.CreateBookingAsync(ev.Id, TestUserId);

        await service.CancelBookingAsync(booking.Id, TestUserId, isAdmin: false);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CancelBookingAsync(booking.Id, TestUserId, isAdmin: false));
    }

    [Fact]
    public async Task CancelBookingAsync_NonExisting_ThrowsNotFoundException()
    {
        var (service, _) = BookingServiceFactory.Create();

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.CancelBookingAsync(Guid.NewGuid(), TestUserId, isAdmin: false));
    }

    // ---------- существующие негативные сценарии ----------

    [Fact]
    public async Task CreateBookingAsync_NonExistingEvent_ThrowsNotFoundException()
    {
        var (service, _) = BookingServiceFactory.Create();

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.CreateBookingAsync(Guid.NewGuid(), TestUserId));
    }

    [Fact]
    public async Task CreateBookingAsync_DeletedEvent_ThrowsNotFoundException()
    {
        var (service, context) = BookingServiceFactory.Create();
        var ev = SeedEvent(context);
        var id = ev.Id;

        context.Events.Remove(ev);
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.CreateBookingAsync(id, TestUserId));
    }

    [Fact]
    public async Task CreateBookingAsync_NoSeats_ThrowsNoAvailableSeatsException()
    {
        var eventItem = CreateTestEvent(totalSeats: 1);
        var service = CreateBookingService(eventItem);

        await service.CreateBookingAsync(eventItem.Id, TestUserId);

        await Assert.ThrowsAsync<NoAvailableSeatsException>(
            () => service.CreateBookingAsync(eventItem.Id, TestUserId));
    }

    [Fact]
    public async Task CreateBooking_DecreasesAvailableSeats()
    {
        var eventItem = CreateTestEvent(totalSeats: 5);
        var service = CreateBookingService(eventItem);

        await service.CreateBookingAsync(eventItem.Id, TestUserId);

        Assert.Equal(4, eventItem.AvailableSeats);
    }

    // ---------- конкурентность ----------

    [Fact]
    public async Task ConcurrentBookings_DoNotOverbook()
    {
        var eventItem = CreateTestEvent(totalSeats: 5);
        var service = CreateBookingService(eventItem);

        var tasks = Enumerable.Range(0, 20)
            .Select(_ => Task.Run(() => service.CreateBookingAsync(eventItem.Id, TestUserId)))
            .ToArray();

        var results = await Task.WhenAll(tasks.Select(RunAsync));

        Assert.Equal(5, results.Count(r => r.Success));
        Assert.Equal(15, results.Count(r => r.Exception is NoAvailableSeatsException));
        Assert.Equal(0, eventItem.AvailableSeats);
    }

    [Fact]
    public async Task ConcurrentBookings_ProduceUniqueIds()
    {
        var eventItem = CreateTestEvent(totalSeats: 10);
        var service = CreateBookingService(eventItem);

        var tasks = Enumerable.Range(0, 10)
            .Select(_ => Task.Run(() => service.CreateBookingAsync(eventItem.Id, TestUserId)))
            .ToArray();

        var bookings = await Task.WhenAll(tasks);
        Assert.Equal(10, bookings.Select(b => b.Id).Distinct().Count());
    }

    [Fact]
    public async Task ConcurrentBookings_WithSeparateServiceInstances_DoNotOverbook()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var seedContext = new AppDbContext(options);
        var @event = new Event("Test", "", DateTime.UtcNow.AddHours(1), DateTime.UtcNow.AddHours(2), 5);
        seedContext.Events.Add(@event);
        await seedContext.SaveChangesAsync();

        var tasks = Enumerable.Range(0, 20).Select(async _ =>
        {
            await using var context = new AppDbContext(options);
            var service = new BookingService(
                new BookingRepository(context),
                new EventRepository(context, NullLogger<EventRepository>.Instance),
                NullLogger<BookingService>.Instance);

            try
            {
                await service.CreateBookingAsync(@event.Id, TestUserId);
                return true;
            }
            catch (NoAvailableSeatsException)
            {
                return false;
            }
        }).ToArray();

        var results = await Task.WhenAll(tasks);
        Assert.Equal(5, results.Count(r => r));
        Assert.Equal(15, results.Count(r => !r));
    }

    private static async Task<(bool Success, Exception? Exception)> RunAsync(Task t)
    {
        try { await t; return (true, null); }
        catch (Exception ex) { return (false, ex); }
    }
}