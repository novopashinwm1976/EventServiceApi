using EventServiceApi.Application.Interfaces;
using EventServiceApi.Data;
using EventServiceApi.Infrastructure.Repositories;
using EventServiceApi.Infrastructure.Seed;

using Microsoft.EntityFrameworkCore;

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
    public static async Task<IApplicationBuilder> ApplyMigrationsAndSeedAsync(this IApplicationBuilder app)
    {
        using var scope = app.ApplicationServices.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Схема создаётся/обновляется миграциями, а не EnsureCreated().
        await context.Database.MigrateAsync();

        await DbSeeder.SeedEventsAsync(context);

        return app;
    }
}