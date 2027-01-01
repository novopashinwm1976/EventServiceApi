using EventServiceApi.Application.DTO;
using EventServiceApi.Application.Interfaces;
using EventServiceApi.Domain.Enum;
using EventServiceApi.Domain.Models;

using Microsoft.Extensions.Logging;

namespace EventServiceApi.Application.Services;

/// <summary> Сервис для работы с пользователи </summary>
public class UserService(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator,
    ILogger<UserService> logger) : IUserService
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IPasswordHasher _passwordHasher = passwordHasher;
    private readonly IJwtTokenGenerator _jwtTokenGenerator = jwtTokenGenerator;
    private readonly ILogger<UserService> _logger = logger;

    ///<inheritdoc/>
    public async Task RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Login))
            throw new ArgumentException("Логин обязателен для заполнения.");

        if (string.IsNullOrWhiteSpace(request.Password))
            throw new ArgumentException("Пароль обязателен для заполнения.");

        var login = request.Login.Trim();

        if (await _userRepository.ExistsByLoginAsync(login, ct))
            throw new ArgumentException("Пользователь с таким логином уже существует.");

        var role = request.Role ?? UserRole.User;
        var passwordHash = _passwordHasher.Hash(request.Password);

        var user = new User(login, passwordHash, role);

        await _userRepository.AddAsync(user, ct);

        _logger.LogInformation("Зарегистрирован пользователь {Login} с ролью {Role}", login, role);
    }

    /// <inheritdoc/>
    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var login = request.Login?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;

        var user = await _userRepository.GetByLoginAsync(login, ct);

        // Одно и то же сообщение для «не найден» и «неверный пароль» — защита от перебора.
        if (user is null || !_passwordHasher.Verify(password, user.PasswordHash))
            throw new ArgumentException("Неверный логин или пароль.");

        var token = _jwtTokenGenerator.Generate(user);
        return new LoginResponse(token);
    }
}