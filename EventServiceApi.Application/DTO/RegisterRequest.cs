using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

using EventServiceApi.Domain.Enum;

namespace EventServiceApi.Application.DTO;

/// <summary>
/// Запрос на создание пользователя
/// </summary>
public class RegisterRequest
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

    /// <summary>Роль. По умолчанию User. Для тестирования допускается Admin.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public UserRole? Role { get; set; }
}