using EventServiceApi.Domain.Models;

namespace EventServiceApi.Application.Interfaces;

/// <summary>
/// Генератор токена для входа в систему
/// </summary>
public interface IJwtTokenGenerator
{
    /// <summary>
    /// Генерируем токен в зависимости от прав пользователя
    /// </summary>
    /// <param name="user">Пользователь</param>
    /// <returns></returns>
    string Generate(User user);
}
