using InsuranceApp.Application.Abstractions;
using InsuranceApp.Application.Auth;
using InsuranceApp.Application.Common;
using InsuranceApp.Domain.Entities;
using InsuranceApp.Infrastructure.Persistence;
using InsuranceApp.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace InsuranceApp.UnitTests.Auth;

public class AuthServiceTests : IDisposable
{
    private const string Client = "10.0.0.1";
    private const string ValidPassword = "Passw0rd123";

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
    private readonly AppDbContext _db;
    private readonly JwtTokenService _tokens;
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

        _tokens = new JwtTokenService(Options.Create(new JwtOptions
        {
            Issuer = "test",
            Audience = "test",
            SigningKey = new string('k', 64),
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        }));

        var attempts = new MemoryLoginAttemptTracker(
            new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new LoginProtectionOptions { MaxFailedAttempts = 3, WindowSeconds = 900 }));

        _sut = new AuthService(_db, new FakePasswordHasher(), _tokens, attempts,
            new RegisterRequestValidator(), new LoginRequestValidator(), new RefreshTokenRequestValidator(),
            _clock, NullLogger<AuthService>.Instance);
    }

    public void Dispose() => _db.Dispose();

    // ---------- register ----------

    [Fact]
    public async Task Register_valid_user_returns_id_and_username_only()
    {
        var result = await _sut.RegisterAsync(new RegisterRequest("budi.santoso", ValidPassword));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Username.ShouldBe("budi.santoso");
        var stored = await _db.Users.SingleAsync();
        stored.Id.ShouldBe(result.Value.Id);
        stored.Role.ShouldBe(Roles.User);
        stored.PasswordHash.ShouldNotBe(ValidPassword);
    }

    [Fact]
    public async Task Register_existing_username_with_other_case_returns_conflict()
    {
        await _sut.RegisterAsync(new RegisterRequest("budi", ValidPassword));

        var result = await _sut.RegisterAsync(new RegisterRequest("BUDI", "Other1234"));

        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        (await _db.Users.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Register_invalid_input_returns_validation_errors_keyed_by_field()
    {
        var result = await _sut.RegisterAsync(new RegisterRequest(null, "short"));

        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.Keys.ShouldBe(["username", "password"], ignoreOrder: true);
        (await _db.Users.AnyAsync()).ShouldBeFalse();
    }

    // ---------- login ----------

    [Fact]
    public async Task Login_valid_credentials_returns_tokens()
    {
        await _sut.RegisterAsync(new RegisterRequest("budi", ValidPassword));

        var result = await _sut.LoginAsync(new LoginRequest("Budi", ValidPassword), Client);

        result.IsSuccess.ShouldBeTrue();
        result.Value.AccessToken.ShouldNotBeNullOrWhiteSpace();
        result.Value.RefreshToken.ShouldNotBeNullOrWhiteSpace();
        result.Value.AccessTokenExpiresAt.ShouldBe(_clock.GetUtcNow().UtcDateTime.AddMinutes(15));
        (await _db.RefreshTokens.SingleAsync()).TokenHash.ShouldNotBe(result.Value.RefreshToken);
    }

    [Fact]
    public async Task Login_wrong_password_and_unknown_user_return_same_error()
    {
        await _sut.RegisterAsync(new RegisterRequest("budi", ValidPassword));

        var wrongPassword = await _sut.LoginAsync(new LoginRequest("budi", "Wrong1234"), Client);
        var unknownUser = await _sut.LoginAsync(new LoginRequest("nobody", ValidPassword), Client);

        wrongPassword.Error!.Type.ShouldBe(ErrorType.Unauthorized);
        unknownUser.Error.ShouldBe(wrongPassword.Error);
    }

    [Fact]
    public async Task Login_after_too_many_failures_returns_too_many_requests_even_with_right_password()
    {
        await _sut.RegisterAsync(new RegisterRequest("budi", ValidPassword));
        for (var i = 0; i < 3; i++)
            await _sut.LoginAsync(new LoginRequest("budi", "Wrong1234"), Client);

        var result = await _sut.LoginAsync(new LoginRequest("budi", ValidPassword), Client);

        result.Error!.Type.ShouldBe(ErrorType.TooManyRequests);
    }

    [Fact]
    public async Task Login_missing_fields_returns_validation_error()
    {
        var result = await _sut.LoginAsync(new LoginRequest("", null), Client);

        result.Error!.Type.ShouldBe(ErrorType.Validation);
    }

    // ---------- refresh ----------

    [Fact]
    public async Task Refresh_rotates_token_and_old_one_stops_working()
    {
        var login = await RegisterAndLoginAsync();

        var refreshed = await _sut.RefreshAsync(new RefreshTokenRequest(login.RefreshToken));

        refreshed.IsSuccess.ShouldBeTrue();
        refreshed.Value.RefreshToken.ShouldNotBe(login.RefreshToken);
        var reuse = await _sut.RefreshAsync(new RefreshTokenRequest(login.RefreshToken));
        reuse.Error!.Type.ShouldBe(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task Refresh_reusing_rotated_token_revokes_all_tokens_of_user()
    {
        var login = await RegisterAndLoginAsync();
        var refreshed = await _sut.RefreshAsync(new RefreshTokenRequest(login.RefreshToken));

        await _sut.RefreshAsync(new RefreshTokenRequest(login.RefreshToken)); // reuse

        (await _db.RefreshTokens.AllAsync(t => t.RevokedAt != null)).ShouldBeTrue();
        var newest = await _sut.RefreshAsync(new RefreshTokenRequest(refreshed.Value.RefreshToken));
        newest.Error!.Type.ShouldBe(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task Refresh_expired_token_returns_unauthorized()
    {
        var login = await RegisterAndLoginAsync();
        _clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromSeconds(1));

        var result = await _sut.RefreshAsync(new RefreshTokenRequest(login.RefreshToken));

        result.Error!.Type.ShouldBe(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task Refresh_unknown_token_returns_unauthorized()
    {
        var result = await _sut.RefreshAsync(new RefreshTokenRequest("does-not-exist"));

        result.Error!.Type.ShouldBe(ErrorType.Unauthorized);
    }

    // ---------- logout ----------

    [Fact]
    public async Task Logout_revokes_token_is_idempotent_and_blocks_refresh()
    {
        var login = await RegisterAndLoginAsync();
        var userId = (await _db.Users.SingleAsync()).Id;

        (await _sut.LogoutAsync(new RefreshTokenRequest(login.RefreshToken), userId)).IsSuccess.ShouldBeTrue();
        (await _sut.LogoutAsync(new RefreshTokenRequest(login.RefreshToken), userId)).IsSuccess.ShouldBeTrue();

        var refresh = await _sut.RefreshAsync(new RefreshTokenRequest(login.RefreshToken));
        refresh.Error!.Type.ShouldBe(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task Logout_with_token_of_another_user_changes_nothing()
    {
        var login = await RegisterAndLoginAsync();

        await _sut.LogoutAsync(new RefreshTokenRequest(login.RefreshToken), Guid.NewGuid());

        (await _db.RefreshTokens.SingleAsync()).RevokedAt.ShouldBeNull();
    }

    private async Task<TokenResponse> RegisterAndLoginAsync()
    {
        await _sut.RegisterAsync(new RegisterRequest("budi", ValidPassword));
        return (await _sut.LoginAsync(new LoginRequest("budi", ValidPassword), Client)).Value;
    }

    /// <summary>Fast stand-in for the real PBKDF2 hasher.</summary>
    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public string Hash(string password) => "hashed:" + password;
        public bool Verify(string password, string? passwordHash) => passwordHash == "hashed:" + password;
    }
}
