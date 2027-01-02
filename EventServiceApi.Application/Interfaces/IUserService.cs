using EventServiceApi.Application.DTO;

namespace EventServiceApi.Application.Interfaces;

/// <summary>
/// Интерфейс сервиса пользователей
/// </summary>
public interface IUserService
{
    /// <summary>
    /// Зарегистрировать пользователя
    /// </summary>
    /// <param name="request">запрос на создание пользователя</param>
    /// <param name="ct">токен отмены</param>
    /// <returns></returns>
    Task RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    
    /// <summary>
    /// Вход в систему
    /// </summary>
    /// <param name="request">запрос для log in</param>
    /// <param name="ct">токен отмены</param>
    /// <returns></returns>
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
}