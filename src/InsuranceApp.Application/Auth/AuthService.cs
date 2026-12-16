using FluentValidation;
using InsuranceApp.Application.Abstractions;
using InsuranceApp.Application.Common;
using InsuranceApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InsuranceApp.Application.Auth;

public interface IAuthService
{
    Task<Result<RegisterResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<Result<TokenResponse>> LoginAsync(LoginRequest request, string clientKey, CancellationToken ct = default);
    Task<Result<TokenResponse>> RefreshAsync(RefreshTokenRequest request, CancellationToken ct = default);
    Task<Result> LogoutAsync(RefreshTokenRequest request, Guid userId, CancellationToken ct = default);
}

public sealed class AuthService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ILoginAttemptTracker loginAttempts,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator,
    IValidator<RefreshTokenRequest> refreshValidator,
    TimeProvider clock,
    ILogger<AuthService> logger) : IAuthService
{
    // One message for unknown user and wrong password, so callers cannot probe for usernames.
    public const string InvalidCredentialsMessage = "Invalid username or password.";
    public const string InvalidRefreshTokenMessage = "Refresh token is invalid or expired.";
    public const string TooManyAttemptsMessage = "Too many failed login attempts. Try again later.";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<Result<RegisterResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var validation = await registerValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return Error.Validation(validation);

        var username = request.Username!;
        var normalized = User.Normalize(username);
        if (await db.Users.AnyAsync(u => u.NormalizedUsername == normalized, ct))
            return Error.Conflict("Username is already taken.");

        var user = new User(username, passwordHasher.Hash(request.Password!), Roles.User, Now);
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("User {UserId} registered", user.Id);
        return new RegisterResponse(user.Id, user.Username);
    }

    public async Task<Result<TokenResponse>> LoginAsync(LoginRequest request, string clientKey, CancellationToken ct = default)
    {
        var validation = await loginValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return Error.Validation(validation);

        if (loginAttempts.IsLockedOut(clientKey))
        {
            logger.LogWarning("Login blocked for client {ClientKey}: too many failed attempts", clientKey);
            return Error.TooManyRequests(TooManyAttemptsMessage);
        }

        var normalized = User.Normalize(request.Username!);
        var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedUsername == normalized, ct);

        if (!passwordHasher.Verify(request.Password!, user?.PasswordHash) || user is null)
        {
            loginAttempts.RecordFailure(clientKey);
            logger.LogWarning("Failed login for client {ClientKey}", clientKey);
            return Error.Unauthorized(InvalidCredentialsMessage);
        }

        loginAttempts.Reset(clientKey);
        logger.LogInformation("User {UserId} logged in", user.Id);
        return await IssueTokensAsync(user, replacing: null, ct);
    }

    public async Task<Result<TokenResponse>> RefreshAsync(RefreshTokenRequest request, CancellationToken ct = default)
    {
        var validation = await refreshValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return Error.Validation(validation);

        var hash = tokenService.HashRefreshToken(request.RefreshToken!);
        var stored = await db.RefreshTokens
            .Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored is null)
            return Error.Unauthorized(InvalidRefreshTokenMessage);

        if (stored.IsRevoked)
        {
            // A rotated token came back: it may be stolen. Revoke the whole token family of this user.
            if (stored.ReplacedByTokenId is not null)
            {
                await RevokeAllAsync(stored.UserId, ct);
                logger.LogWarning("Refresh token reuse detected for user {UserId}; all tokens revoked", stored.UserId);
            }
            return Error.Unauthorized(InvalidRefreshTokenMessage);
        }

        if (stored.IsExpired(Now))
            return Error.Unauthorized(InvalidRefreshTokenMessage);

        try
        {
            return await IssueTokensAsync(stored.User, replacing: stored, ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request rotated the same token at the same moment. Only one may win.
            logger.LogWarning("Concurrent refresh for user {UserId} rejected", stored.UserId);
            return Error.Unauthorized(InvalidRefreshTokenMessage);
        }
    }

    public async Task<Result> LogoutAsync(RefreshTokenRequest request, Guid userId, CancellationToken ct = default)
    {
        var validation = await refreshValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return Error.Validation(validation);

        var hash = tokenService.HashRefreshToken(request.RefreshToken!);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);

        // Idempotent: an unknown, revoked or foreign token still gives success, and nothing changes.
        if (stored is not null && stored.UserId == userId && !stored.IsRevoked)
        {
            stored.Revoke(Now);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("User {UserId} logged out", userId);
        }

        return Result.Success();
    }

    private async Task<TokenResponse> IssueTokensAsync(User user, RefreshToken? replacing, CancellationToken ct)
    {
        var now = Now;
        var accessToken = tokenService.CreateAccessToken(user, now);

        var rawRefreshToken = tokenService.GenerateRefreshToken();
        var refreshToken = new RefreshToken(
            user.Id, tokenService.HashRefreshToken(rawRefreshToken), now + tokenService.RefreshTokenLifetime, now);

        db.RefreshTokens.Add(refreshToken);
        replacing?.Revoke(now, replacedBy: refreshToken.Id);
        await db.SaveChangesAsync(ct);

        return new TokenResponse(accessToken.Token, accessToken.ExpiresAt, rawRefreshToken, refreshToken.ExpiresAt);
    }

    private async Task RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        var now = Now;
        var active = await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var token in active)
            token.Revoke(now);

        await db.SaveChangesAsync(ct);
    }
}
