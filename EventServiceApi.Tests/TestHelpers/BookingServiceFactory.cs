using EventServiceApi.Application.Services;
using EventServiceApi.Infrastructure.Data;
using EventServiceApi.Infrastructure.Repositories;

using Microsoft.Extensions.Logging.Abstractions;

namespace EventServiceApi.Tests.TestHelpers;

public class BookingServiceFactory
{
    /// <summary>
    /// Создаёт BookingService поверх изолированной in-memory БД.
    /// </summary>
    public static (BookingService Service, AppDbContext Context) Create()
    {
        var context = InMemoryDbContextFactory.Create();
        var eventRepo = new EventRepository(context, NullLogger<EventRepository>.Instance);
        var bookingRepo = new BookingRepository(context);
        var logger = NullLogger<BookingService>.Instance;
        var service = new BookingService(bookingRepo, eventRepo, logger);

        return new(service, context);
    }
}