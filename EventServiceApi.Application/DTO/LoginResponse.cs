namespace EventServiceApi.Application.DTO;

/// <summary>
/// Ответ при логине пользователя
/// </summary>
/// <param name="Token">Сгенерированный токен для пользователя</param>
public record LoginResponse(string Token);