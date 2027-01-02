using EventServiceApi.Domain.Models;

namespace EventServiceApi.Application.Interfaces;

/// <summary>
/// Интерфейс репозитария пользователя. Инкапсулирует всю работу с DbContext для сущности Booking.
/// </summary>
public interface IUserRepository
{
    /// <summary>
    /// Получение пользователя по его id
    /// </summary>
    /// <param name="id">id пользователя</param>
    /// <param name="ct">токен отмены</param>
    /// <returns>Пользователь</returns>
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Получение пользователя по его логину
    /// </summary>
    /// <param name="login">логин пользователя</param>
    /// <param name="ct">токен отмены</param>
    /// <returns>пользователь</returns>
    Task<User?> GetByLoginAsync(string login, CancellationToken ct = default);
    
    /// <summary>
    /// Проверка существования пользователя используя его логин
    /// </summary>
    /// <param name="login">логин пользователя</param>
    /// <param name="ct">токен отмены</param>
    /// <returns>true - если существует</returns>
    Task<bool> ExistsByLoginAsync(string login, CancellationToken ct = default);
    
    /// <summary>
    /// Добавить пользователя
    /// </summary>
    /// <param name="user">Пользователь</param>
    /// <param name="ct">токен отмены</param>
    /// <returns></returns>
    Task AddAsync(User user, CancellationToken ct = default);
}