using InsuranceApp.Domain.Entities;

namespace InsuranceApp.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>
    /// Checks a password. When <paramref name="passwordHash"/> is null (unknown user), it still runs a full
    /// hash check against a dummy value, so response time does not reveal whether the username exists.
    /// </summary>
    bool Verify(string password, string? passwordHash);
}

public sealed record AccessToken(string Token, DateTime ExpiresAt);

public interface ITokenService
{
    TimeSpan RefreshTokenLifetime { get; }
    AccessToken CreateAccessToken(User user, DateTime nowUtc);

    /// <summary>Creates a random, opaque refresh token. Give it to the client; store only its hash.</summary>
    string GenerateRefreshToken();

    string HashRefreshToken(string refreshToken);
}

/// <summary>Counts failed logins per client and blocks the client after too many.</summary>
public interface ILoginAttemptTracker
{
    bool IsLockedOut(string clientKey);
    void RecordFailure(string clientKey);
    void Reset(string clientKey);
}
