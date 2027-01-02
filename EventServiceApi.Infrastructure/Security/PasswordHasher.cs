using System.Security.Cryptography;
using System.Text;

using EventServiceApi.Application.Interfaces;

namespace EventServiceApi.Infrastructure.Security;

/// <summary>
/// Хеширование паролей SHA-256 (по условиям задания).
/// В продакшне рекомендуется PBKDF2/BCrypt/Argon2.
/// </summary>
public class PasswordHasher : IPasswordHasher
{
    ///<inheritdoc/>
    public string Hash(string password)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(bytes);
    }

    ///<inheritdoc/>
    public bool Verify(string password, string hash)
    {
        var computed = Hash(password);

        // Сравнение за постоянное время — защита от timing-атак.
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(computed),
            Encoding.UTF8.GetBytes(hash));
    }
}
