using InsuranceApp.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace InsuranceApp.Infrastructure.Security;

/// <summary>
/// PBKDF2 (HMAC-SHA512, 100,000 iterations, random 128-bit salt) through ASP.NET Core Identity's hasher.
/// Chosen over bcrypt because bcrypt ignores bytes after 72, and the password policy allows 128 characters.
/// </summary>
public sealed class PasswordHasher : Application.Abstractions.IPasswordHasher
{
    private static readonly PasswordHasher<User> Hasher = new();
    private static readonly Lazy<string> DummyHash = new(() => Hasher.HashPassword(null!, Guid.NewGuid().ToString()));

    public string Hash(string password) => Hasher.HashPassword(null!, password);

    public bool Verify(string password, string? passwordHash)
    {
        var result = Hasher.VerifyHashedPassword(null!, passwordHash ?? DummyHash.Value, password);
        return passwordHash is not null && result != PasswordVerificationResult.Failed;
    }
}
