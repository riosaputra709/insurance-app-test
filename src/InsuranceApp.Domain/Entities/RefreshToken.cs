namespace InsuranceApp.Domain.Entities;

/// <summary>
/// Opaque refresh token. Only a SHA-256 hash of the token is stored, never the token itself.
/// </summary>
public class RefreshToken
{
    private RefreshToken() { } // EF Core

    public RefreshToken(Guid userId, string tokenHash, DateTime expiresAt, DateTime nowUtc)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        TokenHash = tokenHash;
        ExpiresAt = expiresAt;
        CreatedAt = nowUtc;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTime ExpiresAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public Guid? ReplacedByTokenId { get; private set; }

    public User User { get; private set; } = null!;

    public bool IsRevoked => RevokedAt is not null;
    public bool IsExpired(DateTime nowUtc) => nowUtc >= ExpiresAt;
    public bool IsActive(DateTime nowUtc) => !IsRevoked && !IsExpired(nowUtc);

    public void Revoke(DateTime nowUtc, Guid? replacedBy = null)
    {
        if (IsRevoked) return;
        RevokedAt = nowUtc;
        ReplacedByTokenId = replacedBy;
    }
}
