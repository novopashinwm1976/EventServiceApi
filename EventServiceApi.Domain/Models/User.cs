using EventServiceApi.Domain.Enum;

namespace EventServiceApi.Domain.Models;

/// <summary>
/// Пользователь системы
/// </summary>
public class User
{
    /// <summary>
    /// Идентификатор пользователя
    /// </summary>
    public Guid Id { get; private set; } = Guid.NewGuid();

    /// <summary>
    /// Логин пользователя
    /// </summary>
    public string Login { get; private set; } = string.Empty;

    /// <summary>
    /// Хэш пользователя
    /// </summary>
    public string PasswordHash { get; private set; } = string.Empty;

    /// <summary>
    /// Роль пользователя
    /// </summary>
    public UserRole Role { get; private set; }

    /// <summary>
    /// Бронирования
    /// </summary>
    public ICollection<Booking> Bookings { get; set; } = [];

    private User() { }

    /// <summary>
    /// Конструктор класса
    /// </summary>
    /// <param name="login">логин</param>
    /// <param name="passwordHash">хэш пароля</param>
    /// <param name="role">роль</param>
    /// <exception cref="ArgumentException">Исключения, если не заполнен логин или пароль</exception>
    public User(string login, string passwordHash, UserRole role)
    {
        if (string.IsNullOrWhiteSpace(login))
            throw new ArgumentException("Логин обязателен для заполнения.", nameof(login));

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Хеш пароля обязателен для заполнения.", nameof(passwordHash));

        Login = login.Trim();
        PasswordHash = passwordHash;
        Role = role;
    }
}