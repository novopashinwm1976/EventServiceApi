using EventServiceApi.Application.Interfaces;
using EventServiceApi.Infrastructure.Data;
using EventServiceApi.Infrastructure.Repositories;
using EventServiceApi.Infrastructure.Seed;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventServiceApi.Infrastructure;

/// <summary>
/// Extension метод для регистрации инфраструктурных сервисов в контейнере зависимостей.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Регистрация инфраструктурных сервисов в контейнере зависимостей.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // База данных — PostgreSQL. Схема управляется миграциями.
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        // Репозитории — Scoped, т.к. зависят от Scoped-контекста.
        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();

        return services;
    }

    /// <summary>
    /// Применить миграции и заполнить БД тестовыми данными при старте приложения.
    /// </summary>
    public static async Task ApplyMigrationsAndSeedAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.MigrateAsync();
        await DbSeeder.SeedEventsAsync(context);
    }
}