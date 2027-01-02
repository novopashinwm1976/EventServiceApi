using EventServiceApi.Application.DTO;
using EventServiceApi.Application.Interfaces;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventServiceApi.Presentation.Controllers;

/// <summary>
/// Аутентификация: регистрация и вход
/// </summary>
[ApiController]
[Route("auth")]
public class AuthController(IUserService userService) : ControllerBase
{
    private readonly IUserService _userService = userService;

    /// <summary>
    /// Регистрация пользователя. Доступна без токена.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        await _userService.RegisterAsync(request, ct);
        return NoContent();
    }

    /// <summary>
    /// Вход: возвращает JWT-токен. Доступен без токена.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var response = await _userService.LoginAsync(request, ct);
        return Ok(response);
    }
}