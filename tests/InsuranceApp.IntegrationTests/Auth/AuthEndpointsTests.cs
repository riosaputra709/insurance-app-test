using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InsuranceApp.Application.Auth;
using Shouldly;

namespace InsuranceApp.IntegrationTests.Auth;

public class AuthEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static string NewUsername() => "user_" + Guid.NewGuid().ToString("N")[..12];

    [Fact]
    public async Task Register_returns_201_with_id_and_username_and_no_secrets()
    {
        var username = NewUsername();

        var response = await _client.PostAsJsonAsync("/api/auth/register", new { username, password = "Passw0rd123" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body).RootElement;
        json.GetProperty("username").GetString().ShouldBe(username);
        Guid.TryParse(json.GetProperty("id").GetString(), out _).ShouldBeTrue();
        body.ShouldNotContain("Passw0rd123");
        body.ShouldNotContain("token", Case.Insensitive);
    }

    [Fact]
    public async Task Register_duplicate_username_returns_409()
    {
        var username = NewUsername();
        await _client.PostAsJsonAsync("/api/auth/register", new { username, password = "Passw0rd123" });

        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new { username = username.ToUpperInvariant(), password = "Other12345" });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Register_missing_fields_returns_400_with_errors_per_field()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register", new { });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors");
        errors.TryGetProperty("username", out _).ShouldBeTrue();
        errors.TryGetProperty("password", out _).ShouldBeTrue();
    }

    [Theory]
    [InlineData("ok_name", "weak")]
    [InlineData("bad name!", "Passw0rd123")]
    public async Task Register_invalid_values_returns_400(string username, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register", new { username, password });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Login_returns_tokens_and_expiry()
    {
        var tokens = await factory.RegisterAndLoginAsync(_client);

        tokens.AccessToken.ShouldNotBeNullOrWhiteSpace();
        tokens.RefreshToken.ShouldNotBeNullOrWhiteSpace();
        tokens.AccessTokenExpiresAt.ShouldBeGreaterThan(DateTime.UtcNow);
    }

    [Fact]
    public async Task Login_wrong_password_and_unknown_user_give_identical_401()
    {
        var username = NewUsername();
        await _client.PostAsJsonAsync("/api/auth/register", new { username, password = "Passw0rd123" });

        var wrong = await _client.PostAsJsonAsync("/api/auth/login", new { username, password = "Wrong12345" });
        var unknown = await _client.PostAsJsonAsync("/api/auth/login", new { username = NewUsername(), password = "Wrong12345" });

        wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        Detail(await wrong.Content.ReadAsStringAsync()).ShouldBe(Detail(await unknown.Content.ReadAsStringAsync()));
        (await wrong.Content.ReadAsStringAsync()).ShouldNotContain("accessToken");
    }

    [Fact]
    public async Task Login_missing_credentials_returns_400()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new { username = "x" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Seeded_admin_can_log_in()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new { username = ApiFactory.AdminUsername, password = ApiFactory.AdminPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_rotates_and_reuse_of_old_token_returns_401_and_revokes_family()
    {
        var tokens = await factory.RegisterAndLoginAsync(_client);

        var first = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = tokens.RefreshToken });
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rotated = (await first.Content.ReadFromJsonAsync<TokenResponse>())!;
        rotated.RefreshToken.ShouldNotBe(tokens.RefreshToken);

        var reuse = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = tokens.RefreshToken });
        reuse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var afterRevoke = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = rotated.RefreshToken });
        afterRevoke.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_unknown_token_returns_401()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "not-a-real-token" });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_returns_204_is_idempotent_and_refresh_then_fails()
    {
        var tokens = await factory.RegisterAndLoginAsync(_client);
        var authed = factory.CreateClient(tokens.AccessToken);

        (await authed.PostAsJsonAsync("/api/auth/logout", new { refreshToken = tokens.RefreshToken }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await authed.PostAsJsonAsync("/api/auth/logout", new { refreshToken = tokens.RefreshToken }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var refresh = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = tokens.RefreshToken });
        refresh.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Protected_endpoint_without_token_returns_401()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = "x" });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_token_sent_as_bearer_returns_401()
    {
        var tokens = await factory.RegisterAndLoginAsync(_client);
        var client = factory.CreateClient(tokens.RefreshToken);

        var response = await client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = tokens.RefreshToken });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Tampered_access_token_returns_401()
    {
        var tokens = await factory.RegisterAndLoginAsync(_client);
        var parts = tokens.AccessToken.Split('.');
        var tampered = $"{parts[0]}.{parts[1]}.{new string('A', parts[2].Length)}";
        var client = factory.CreateClient(tampered);

        var response = await client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = tokens.RefreshToken });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Swagger_documents_bearer_scheme()
    {
        var json = await _client.GetStringAsync("/swagger/v1/swagger.json");

        var doc = JsonDocument.Parse(json).RootElement;
        doc.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer")
            .GetProperty("scheme").GetString().ShouldBe("bearer");
    }

    private static string? Detail(string problemJson) =>
        JsonDocument.Parse(problemJson).RootElement.GetProperty("detail").GetString();
}

public class AuthBruteForceTests(LowLimitApiFactory factory) : IClassFixture<LowLimitApiFactory>
{
    [Fact]
    public async Task Too_many_registrations_return_429()
    {
        var client = factory.CreateClient();
        HttpStatusCode last = default;

        for (var i = 0; i < 5; i++)
        {
            var response = await client.PostAsJsonAsync("/api/auth/register",
                new { username = $"bulk_{Guid.NewGuid():N}"[..20], password = "Passw0rd123" });
            last = response.StatusCode;
        }

        last.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Too_many_failed_logins_return_429()
    {
        var client = factory.CreateClient();
        HttpStatusCode last = default;

        for (var i = 0; i < 5; i++)
        {
            var response = await client.PostAsJsonAsync("/api/auth/login",
                new { username = "nobody", password = "Wrong12345" });
            last = response.StatusCode;
        }

        last.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
