using System.ComponentModel.DataAnnotations;

namespace EventServiceApi.Application.DTO;

/// <summary>
/// Запрос для логина пользователя
/// </summary>
public class LoginRequest
{
    /// <summary>
    /// Логин пользователя
    /// </summary>
    [Required(ErrorMessage = "Логин обязателен.")]
    public string Login { get; set; } = string.Empty;

    /// <summary>
    /// Пароль пользователя
    /// </summary>
    [Required(ErrorMessage = "Пароль обязателен.")]
    public string Password { get; set; } = string.Empty;
}