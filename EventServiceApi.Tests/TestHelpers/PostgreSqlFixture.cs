using EventServiceApi.Infrastructure.Data;

using Microsoft.EntityFrameworkCore;

using Testcontainers.PostgreSql;

namespace EventServiceApi.IntegrationTests.TestHelpers;

/// <summary>
/// Общий фикстур для всех интеграционных тестов: один контейнер PostgreSQL на всю коллекцию.
/// Миграции применяются один раз при старте контейнера.
/// </summary>
public class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("eventservice_test")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        // Применяем миграции один раз — схема создаётся миграциями, а не EnsureCreated().
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        await using var context = new AppDbContext(options);
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }
}

/// <summary>
/// Коллекция для шаринга одного контейнера PostgreSQL между всеми тестовыми классами.
/// </summary>
[CollectionDefinition("Postgres")]
public class PostgresCollection : ICollectionFixture<PostgreSqlFixture>
{
}