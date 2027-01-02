namespace EventServiceApi.Application.Interfaces;

/// <summary>
/// Хэшер пароля
/// </summary>
public interface IPasswordHasher
{
    /// <summary>
    /// Получить хэш пароля
    /// </summary>
    /// <param name="password">пароль</param>
    /// <returns>хэш пароля</returns>
    string Hash(string password);
    
    /// <summary>
    /// Проверить пароль, сверив с его хэшем
    /// </summary>
    /// <param name="password">пароль</param>
    /// <param name="hash">хэш</param>
    /// <returns>корректен ли пароль</returns>
    bool Verify(string password, string hash);
}