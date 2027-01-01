using EventServiceApi.Infrastructure.Data;

using Microsoft.EntityFrameworkCore;

namespace EventServiceApi.IntegrationTests.TestHelpers;

/// <summary>
/// Базовый класс интеграционных тестов.
/// Перед каждым тестом очищает данные (таблицы уже созданы миграциями в фикстуре).
/// Тесты не зависят от порядка запуска и друг от друга.
/// </summary>
[Collection("Postgres")]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    private readonly PostgreSqlFixture _fixture;
    protected AppDbContext Context = null!;

    protected IntegrationTestBase(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    public virtual async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_fixture.ConnectionString)
            .Options;

        Context = new AppDbContext(options);

        // Приводим БД к чистому состоянию перед каждым тестом.
        // Порядок важен: сначала дочерние (Bookings), затем родительские (Events).
        await Context.Bookings.ExecuteDeleteAsync();
        await Context.Users.ExecuteDeleteAsync();
        await Context.Events.ExecuteDeleteAsync();
    }

    public virtual async Task DisposeAsync()
    {
        await Context.DisposeAsync();
    }
}