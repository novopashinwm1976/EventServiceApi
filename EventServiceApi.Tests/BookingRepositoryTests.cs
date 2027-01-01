using EventServiceApi.Domain.Enum;
using EventServiceApi.Domain.Models;
using EventServiceApi.Infrastructure.Repositories;
using EventServiceApi.IntegrationTests.TestHelpers;
using EventServiceApi.Infrastructure.Data;

using Microsoft.EntityFrameworkCore;

namespace EventServiceApi.IntegrationTests;

/// <summary>
/// Интеграционные тесты репозитория бронирований на реальной PostgreSQL (Testcontainers).
/// </summary>
public class BookingRepositoryTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    private BookingRepository _bookingRepository = null!;
    private EventRepository _eventRepository = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _bookingRepository = new BookingRepository(Context);
        _eventRepository = new EventRepository(Context, Microsoft.Extensions.Logging.Abstractions.NullLogger<EventRepository>.Instance);
    }

    // ------------------------------------------------------------------
    // Вспомогательные методы
    // ------------------------------------------------------------------

    private async Task<Event> SeedEventAsync(int totalSeats = 10)
    {
        var ev = new Event(
            "Тестовое событие",
            "Описание",
            DateTime.UtcNow.AddHours(1),
            DateTime.UtcNow.AddHours(2),
            totalSeats);

        await _eventRepository.AddAsync(ev);
        await _eventRepository.SaveChangesAsync();
        return ev;
    }

    private async Task<Booking> SeedBookingAsync(Guid eventId, BookingStatus status = BookingStatus.Pending)
    {
        var booking = new Booking
        {
            EventId = eventId,
            Status = status,
            CreatedAt = DateTime.UtcNow
        };

        await _bookingRepository.AddAsync(booking);
        await _bookingRepository.SaveChangesAsync();
        return booking;
    }

    // ==================================================================
    // GetByIdAsync
    // ==================================================================

    [Fact]
    public async Task GetByIdAsync_ExistingBooking_ReturnsBooking()
    {
        var ev = await SeedEventAsync();
        var booking = await SeedBookingAsync(ev.Id);

        var found = await _bookingRepository.GetByIdAsync(booking.Id);

        Assert.NotNull(found);
        Assert.Equal(booking.Id, found!.Id);
        Assert.Equal(ev.Id, found.EventId);
        Assert.Equal(BookingStatus.Pending, found.Status);
    }

    [Fact]
    public async Task GetByIdAsync_NonExisting_ReturnsNull()
    {
        var found = await _bookingRepository.GetByIdAsync(Guid.NewGuid());
        Assert.Null(found);
    }

    // ==================================================================
    // AddAsync + SaveChangesAsync
    // ==================================================================

    [Fact]
    public async Task AddAsync_PersistsBookingToDatabase()
    {
        var ev = await SeedEventAsync();
        var booking = new Booking
        {
            EventId = ev.Id,
            Status = BookingStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        await _bookingRepository.AddAsync(booking);
        await _bookingRepository.SaveChangesAsync();

        // Проверяем через отдельный контекст, что запись реально в БД.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(Context.Database.GetConnectionString())
            .Options;
        await using var verifyContext = new AppDbContext(options);
        var saved = await verifyContext.Bookings.FirstOrDefaultAsync(x => x.Id == booking.Id);

        Assert.NotNull(saved);
        Assert.Equal(ev.Id, saved!.EventId);
        Assert.Equal(BookingStatus.Pending, saved.Status);
    }

    // ==================================================================
    // GetPendingAsync
    // ==================================================================

    [Fact]
    public async Task GetPendingAsync_ReturnsOnlyPendingBookings()
    {
        var ev = await SeedEventAsync();

        var pending1 = await SeedBookingAsync(ev.Id, BookingStatus.Pending);
        var pending2 = await SeedBookingAsync(ev.Id, BookingStatus.Pending);
        await SeedBookingAsync(ev.Id, BookingStatus.Confirmed);
        await SeedBookingAsync(ev.Id, BookingStatus.Rejected);

        var pending = await _bookingRepository.GetPendingAsync();

        Assert.Equal(2, pending.Count);
        Assert.All(pending, b => Assert.Equal(BookingStatus.Pending, b.Status));
        Assert.Contains(pending, b => b.Id == pending1.Id);
        Assert.Contains(pending, b => b.Id == pending2.Id);
    }

    [Fact]
    public async Task GetPendingAsync_EmptyDatabase_ReturnsEmpty()
    {
        var pending = await _bookingRepository.GetPendingAsync();
        Assert.Empty(pending);
    }

    // ==================================================================
    // Обновление статуса (как это делает BookingBackgroundService)
    // ==================================================================

    [Fact]
    public async Task Booking_ConfirmAndSave_PersistsConfirmedStatus()
    {
        var ev = await SeedEventAsync();
        var booking = await SeedBookingAsync(ev.Id);

        // booking отслеживается (получен из SeedBookingAsync через AddAsync)
        booking.Confirm();
        await _bookingRepository.SaveChangesAsync();

        var reloaded = await _bookingRepository.GetByIdAsync(booking.Id);
        Assert.NotNull(reloaded);
        Assert.Equal(BookingStatus.Confirmed, reloaded!.Status);
        Assert.NotNull(reloaded.ProcessedAt);
    }

    [Fact]
    public async Task Booking_RejectAndSave_PersistsRejectedStatus()
    {
        var ev = await SeedEventAsync();
        var booking = await SeedBookingAsync(ev.Id);

        booking.Reject();
        await _bookingRepository.SaveChangesAsync();

        var reloaded = await _bookingRepository.GetByIdAsync(booking.Id);
        Assert.NotNull(reloaded);
        Assert.Equal(BookingStatus.Rejected, reloaded!.Status);
    }

    // ==================================================================
    // Внешний ключ (проверка, что миграция создала связь)
    // ==================================================================

    [Fact]
    public async Task AddAsync_WithNonExistentEvent_ThrowsDbUpdateException()
    {
        // Это подтверждает, что FK bookings.event_id → events.id реально создан миграцией.
        var booking = new Booking
        {
            EventId = Guid.NewGuid(), // несуществующее событие
            Status = BookingStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        await _bookingRepository.AddAsync(booking);

        await Assert.ThrowsAsync<DbUpdateException>(() => _bookingRepository.SaveChangesAsync());
    }

    // ==================================================================
    // Каскадное удаление (OnDelete: Cascade)
    // ==================================================================

    [Fact]
    public async Task RemoveEvent_CascadesDeleteToBookings()
    {
        var ev = await SeedEventAsync();
        var booking = await SeedBookingAsync(ev.Id);

        _eventRepository.Remove(ev);
        await _eventRepository.SaveChangesAsync();

        // Бронь должна быть удалена каскадно.
        var found = await _bookingRepository.GetByIdAsync(booking.Id);
        Assert.Null(found);
    }

    private async Task<User> SeedUserAsync(string login = "tester")
    {
        var user = new User(login, "hash", UserRole.User);
        Context.Users.Add(user);
        await Context.SaveChangesAsync();
        return user;
    }

    private async Task<Booking> SeedBookingAsync(Guid eventId, Guid userId, BookingStatus status = BookingStatus.Pending)
    {
        var booking = new Booking
        {
            EventId = eventId,
            UserId = userId,
            Status = status,
            CreatedAt = DateTime.UtcNow
        };
        await _bookingRepository.AddAsync(booking);
        await _bookingRepository.SaveChangesAsync();
        return booking;
    }
}