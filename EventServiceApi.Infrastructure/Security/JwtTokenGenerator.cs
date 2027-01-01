using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

using EventServiceApi.Application.Interfaces;
using EventServiceApi.Application.Security;
using EventServiceApi.Domain.Models;

using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace EventServiceApi.Infrastructure.Security;

/// <summary>
/// Генератор токенов для работы с системой
/// </summary>
/// <param name="options"></param>
public class JwtTokenGenerator(IOptions<JwtSettings> options) : IJwtTokenGenerator
{
    private readonly JwtSettings _settings = options.Value;

    /// <inheritdoc/>
    public string Generate(User user)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, user.Login),
            new("role", user.Role.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_settings.LifetimeMinutes),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}