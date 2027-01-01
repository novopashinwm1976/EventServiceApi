namespace EventServiceApi.Application.Security;

/// <summary>
/// Параметры JWT из appsettings.json (секция "Jwt")
/// </summary>
public class JwtSettings
{
    /// <summary>
    /// Секретная часть токена
    /// </summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>
    /// Кто выдал токен
    /// </summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>
    /// Для кого предназначен токен
    /// </summary>
    public string Audience { get; set; } = string.Empty;
    
    /// <summary>
    /// Время жизни токена
    /// </summary>
    public int LifetimeMinutes { get; set; } = 60;
}