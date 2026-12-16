namespace InsuranceApp.Domain.Entities;

public class User
{
    private User() { } // EF Core

    public User(string username, string passwordHash, string role, DateTime nowUtc)
    {
        Id = Guid.NewGuid();
        Username = username;
        NormalizedUsername = Normalize(username);
        PasswordHash = passwordHash;
        Role = role;
        CreatedAt = nowUtc;
    }

    public Guid Id { get; private set; }
    public string Username { get; private set; } = null!;

    /// <summary>Upper-invariant copy of <see cref="Username"/>, unique, for case-insensitive lookup.</summary>
    public string NormalizedUsername { get; private set; } = null!;

    public string PasswordHash { get; private set; } = null!;
    public string Role { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }

    public ICollection<RefreshToken> RefreshTokens { get; private set; } = new List<RefreshToken>();

    public static string Normalize(string username) => username.Trim().ToUpperInvariant();
}

public static class Roles
{
    public const string User = "User";
    public const string Admin = "Admin";
}
