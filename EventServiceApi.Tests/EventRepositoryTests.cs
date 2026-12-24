using EventServiceApi.Application.DTO;
using EventServiceApi.Domain.Models;
using EventServiceApi.Infrastructure.Data;
using EventServiceApi.Infrastructure.Repositories;
using EventServiceApi.IntegrationTests.TestHelpers;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EventServiceApi.IntegrationTests;

/// <summary>
/// Интеграционные тесты репозитория событий на реальной PostgreSQL (Testcontainers).
/// </summary>
public class EventRepositoryTests : IntegrationTestBase
{
    private EventRepository _repository = null!;

    public EventRepositoryTests(PostgreSqlFixture fixture) : base(fixture)
    {
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _repository = new EventRepository(Context, NullLogger<EventRepository>.Instance);
    }

    // ------------------------------------------------------------------
    // Вспомогательные методы
    // ------------------------------------------------------------------

    private static Event MakeEvent(
        string title = "Тестовое событие",
        string? description = "Описание",
        DateTime? startAt = null,
        DateTime? endAt = null,
        int totalSeats = 10)
    {
        var start = startAt ?? new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc);
        var end = endAt ?? start.AddHours(2);
        return new Event(title, description, start, end, totalSeats);
    }

    private static EventFilterDto MakeFilter(
        string? title = null,
        DateTime? from = null,
        DateTime? to = null,
        int page = 1,
        int pageSize = 10)
        => new()
        {
            Title = title,
            From = from,
            To = to,
            Page = page,
            PageSize = pageSize
        };

    private async Task<Event> SeedAsync(Event ev)
    {
        await _repository.AddAsync(ev);
        await _repository.SaveChangesAsync();
        return ev;
    }

    // ==================================================================
    // GetByIdAsync
    // ==================================================================

    [Fact]
    public async Task GetByIdAsync_ExistingEvent_ReturnsEvent()
    {
        var ev = await SeedAsync(MakeEvent("Найти меня"));

        var found = await _repository.GetByIdAsync(ev.Id);

        Assert.NotNull(found);
        Assert.Equal(ev.Id, found!.Id);
        Assert.Equal("Найти меня", found.Title);
    }

    [Fact]
    public async Task GetByIdAsync_NonExisting_ReturnsNull()
    {
        var found = await _repository.GetByIdAsync(Guid.NewGuid());
        Assert.Null(found);
    }

    // ==================================================================
    // AddAsync + SaveChangesAsync
    // ==================================================================

    [Fact]
    public async Task AddAsync_PersistsEventToDatabase()
    {
        var ev = MakeEvent("Новое событие", totalSeats: 7);

        await _repository.AddAsync(ev);
        await _repository.SaveChangesAsync();

        // Проверяем через отдельный контекст, что запись реально в БД.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(Context.Database.GetConnectionString())
            .Options;
        await using var verifyContext = new AppDbContext(options);
        var saved = await verifyContext.Events.FirstOrDefaultAsync(x => x.Id == ev.Id);

        Assert.NotNull(saved);
        Assert.Equal("Новое событие", saved!.Title);
        Assert.Equal(7, saved.TotalSeats);
        Assert.Equal(7, saved.AvailableSeats);
    }

    // ==================================================================
    // Remove
    // ==================================================================

    [Fact]
    public async Task Remove_DeletesEventFromDatabase()
    {
        var ev = await SeedAsync(MakeEvent("Удалить меня"));

        _repository.Remove(ev);
        await _repository.SaveChangesAsync();

        var found = await _repository.GetByIdAsync(ev.Id);
        Assert.Null(found);
    }

    // ==================================================================
    // GetAllAsync — без фильтров, сортировка
    // ==================================================================

    [Fact]
    public async Task GetAllAsync_NoFilter_ReturnsAllOrderedByStartAt()
    {
        await SeedAsync(MakeEvent("A", startAt: new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc)));
        await SeedAsync(MakeEvent("B", startAt: new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc)));
        await SeedAsync(MakeEvent("C", startAt: new DateTime(2026, 7, 1, 10, 0, 0, DateTimeKind.Utc)));

        var page = await _repository.GetAllAsync(MakeFilter(pageSize: 100));

        Assert.Equal(3, page.TotalCount);
        Assert.Equal(3, page.Items.Count);
        Assert.Equal(new[] { "B", "A", "C" }, page.Items.Select(e => e.Title).ToArray());
    }

    // ==================================================================
    // GetAllAsync — фильтр по названию
    // ==================================================================

    [Fact]
    public async Task GetAllAsync_FilterByTitle_CaseInsensitivePartial()
    {
        await SeedAsync(MakeEvent("Ежегодная конференция DevCon"));
        await SeedAsync(MakeEvent("Воркшоп по C#"));
        await SeedAsync(MakeEvent("КОНФЕРЕНЦИЯ по кибербезопасности"));

        var page = await _repository.GetAllAsync(MakeFilter(title: "конференция"));

        Assert.Equal(2, page.TotalCount);
        Assert.All(page.Items, e => Assert.Contains("онференц", e.Title.ToLower()));
    }

    // ==================================================================
    // GetAllAsync — фильтр по датам
    // ==================================================================

    [Fact]
    public async Task GetAllAsync_FilterByFrom()
    {
        await SeedAsync(MakeEvent("Раньше",
            startAt: new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)));
        await SeedAsync(MakeEvent("Позже",
            startAt: new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc)));

        var page = await _repository.GetAllAsync(MakeFilter(
            from: new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc)));

        Assert.Equal(1, page.TotalCount);
        Assert.Equal("Позже", page.Items[0].Title);
    }

    [Fact]
    public async Task GetAllAsync_FilterByTo()
    {
        await SeedAsync(MakeEvent("Раньше",
            startAt: new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)));
        await SeedAsync(MakeEvent("Позже",
            startAt: new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc)));

        var page = await _repository.GetAllAsync(MakeFilter(
            to: new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc)));

        Assert.Equal(1, page.TotalCount);
        Assert.Equal("Раньше", page.Items[0].Title);
    }

    [Fact]
    public async Task GetAllAsync_FilterByFromAndTo()
    {
        await SeedAsync(MakeEvent("Раньше",
            startAt: new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)));
        await SeedAsync(MakeEvent("В диапазоне",
            startAt: new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc)));
        await SeedAsync(MakeEvent("Позже",
            startAt: new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc)));

        var page = await _repository.GetAllAsync(MakeFilter(
            from: new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc),
            to: new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc)));

        Assert.Equal(1, page.TotalCount);
        Assert.Equal("В диапазоне", page.Items[0].Title);
    }

    // ==================================================================
    // GetAllAsync — пагинация
    // ==================================================================

    [Fact]
    public async Task GetAllAsync_Pagination_FirstAndSecondPages()
    {
        for (int i = 0; i < 14; i++)
        {
            await SeedAsync(MakeEvent($"Событие {i:D2}",
                startAt: new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc).AddDays(i)));
        }

        var page1 = await _repository.GetAllAsync(MakeFilter(page: 1, pageSize: 10));
        var page2 = await _repository.GetAllAsync(MakeFilter(page: 2, pageSize: 10));

        Assert.Equal(14, page1.TotalCount);
        Assert.Equal(10, page1.Items.Count);
        Assert.Equal(1, page1.Page);
        Assert.Equal(10, page1.PageSize);
        Assert.Equal(2, page1.TotalPages);
        Assert.True(page1.HasNextPage);
        Assert.False(page1.HasPreviousPage);

        Assert.Equal(14, page2.TotalCount);
        Assert.Equal(4, page2.Items.Count);
        Assert.Equal(2, page2.Page);
        Assert.True(page2.HasPreviousPage);
        Assert.False(page2.HasNextPage);
    }

    [Fact]
    public async Task GetAllAsync_Pagination_OutOfRange_ReturnsEmpty()
    {
        await SeedAsync(MakeEvent("Одно событие"));

        var page = await _repository.GetAllAsync(MakeFilter(page: 5, pageSize: 10));

        Assert.Equal(1, page.TotalCount);
        Assert.Empty(page.Items);
        Assert.Equal(5, page.Page);
    }

    // ==================================================================
    // GetAllAsync — комбинированная фильтрация + пагинация
    // ==================================================================

    [Fact]
    public async Task GetAllAsync_CombinedFiltersAndPagination()
    {
        await SeedAsync(MakeEvent("Конференция A",
            startAt: new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc)));
        await SeedAsync(MakeEvent("Конференция B",
            startAt: new DateTime(2026, 5, 5, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 5, 5, 12, 0, 0, DateTimeKind.Utc)));
        await SeedAsync(MakeEvent("Конференция C",
            startAt: new DateTime(2026, 5, 10, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc)));
        await SeedAsync(MakeEvent("Конференция D (июнь)",
            startAt: new DateTime(2026, 6, 15, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc)));
        await SeedAsync(MakeEvent("Воркшоп",
            startAt: new DateTime(2026, 5, 3, 10, 0, 0, DateTimeKind.Utc),
            endAt: new DateTime(2026, 5, 3, 12, 0, 0, DateTimeKind.Utc)));

        var filter = MakeFilter(
            title: "конференция",
            from: new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc),
            to: new DateTime(2026, 5, 31, 23, 59, 59, DateTimeKind.Utc),
            page: 1,
            pageSize: 2);

        var page1 = await _repository.GetAllAsync(filter);
        var page2 = await _repository.GetAllAsync(MakeFilter(
            title: "конференция",
            from: filter.From,
            to: filter.To,
            page: 2,
            pageSize: 2));

        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(2, page1.TotalPages);
        Assert.True(page1.HasNextPage);

        Assert.Single(page2.Items);
        Assert.False(page2.HasNextPage);
        Assert.Equal(3, page2.TotalCount);
    }
}