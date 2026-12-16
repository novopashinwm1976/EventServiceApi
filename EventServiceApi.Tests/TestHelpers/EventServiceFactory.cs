using EventServiceApi.Application.Services;
using EventServiceApi.Infrastructure.Repositories;

using Microsoft.Extensions.Logging.Abstractions;

namespace EventServiceApi.Tests.TestHelpers;

public static class EventServiceFactory
{
    public static EventService Create()
    {
        var context = InMemoryDbContextFactory.Create();
        var repo = new EventRepository(context, NullLogger<EventRepository>.Instance);
        var logger = NullLogger<EventService>.Instance;
        return new EventService(repo, logger);
    }
}