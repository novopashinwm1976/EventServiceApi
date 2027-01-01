using EventServiceApi.Application.Interfaces;
using EventServiceApi.Application.Services;

using Microsoft.Extensions.DependencyInjection;

namespace EventServiceApi.Application;

/// <summary>
/// Extension метод для регистрации сервисов приложения в контейнере зависимостей.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Регистрация сервисов приложения в контейнере зависимостей.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddHostedService<BookingBackgroundService>();
        services.AddScoped<IUserService, UserService>();

        return services;
    }
}