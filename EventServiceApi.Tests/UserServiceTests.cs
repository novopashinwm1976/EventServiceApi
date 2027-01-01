using EventServiceApi.Application.DTO;
using EventServiceApi.Application.Services;
using EventServiceApi.Infrastructure.Data;
using EventServiceApi.Infrastructure.Repositories;
using EventServiceApi.Infrastructure.Security;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EventServiceApi.Tests;

public class UserServiceTests
{
    private static (UserService Service, AppDbContext Context) Create()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var context = new AppDbContext(options);
        var repo = new UserRepository(context);
        var hasher = new PasswordHasher();
        var jwt = new JwtTokenGenerator(Options.Create(new Application.Security.JwtSettings
        {
            Secret = new string('x', 40),
            Issuer = "test",
            Audience = "test",
            LifetimeMinutes = 10
        }));
        var service = new UserService(repo, hasher, jwt, NullLogger<UserService>.Instance);
        return (service, context);
    }

    [Fact]
    public async Task Register_ThenLogin_ReturnsToken()
    {
        var (service, _) = Create();
        await service.RegisterAsync(new RegisterRequest { Login = "alice", Password = "p@ss" });

        var resp = await service.LoginAsync(new LoginRequest { Login = "alice", Password = "p@ss" });

        Assert.False(string.IsNullOrWhiteSpace(resp.Token));
    }

    [Fact]
    public async Task Register_DuplicateLogin_ThrowsArgumentException()
    {
        var (service, _) = Create();
        await service.RegisterAsync(new RegisterRequest { Login = "bob", Password = "1" });

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.RegisterAsync(new RegisterRequest { Login = "bob", Password = "2" }));
    }

    [Fact]
    public async Task Register_PasswordIsHashed_NotEmptyPlain()
    {
        var (service, context) = Create();
        await service.RegisterAsync(new RegisterRequest { Login = "carol", Password = "secret" });

        var user = await context.Users.SingleAsync(u => u.Login == "carol");
        Assert.NotEqual("secret", user.PasswordHash);
        Assert.NotEmpty(user.PasswordHash);
    }

    [Fact]
    public async Task Login_WrongPassword_ThrowsArgumentException()
    {
        var (service, _) = Create();
        await service.RegisterAsync(new RegisterRequest { Login = "dave", Password = "right" });

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.LoginAsync(new LoginRequest { Login = "dave", Password = "wrong" }));
    }

    [Fact]
    public async Task Login_UnknownLogin_ThrowsArgumentException()
    {
        var (service, _) = Create();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.LoginAsync(new LoginRequest { Login = "ghost", Password = "x" }));
    }
}