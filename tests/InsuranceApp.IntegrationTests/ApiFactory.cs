using System.Net.Http.Headers;
using System.Net.Http.Json;
using InsuranceApp.Application.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace InsuranceApp.IntegrationTests;

/// <summary>
/// Runs the real API against a throwaway PostgreSQL container. Needs Docker.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminUsername = "admin";
    public const string AdminPassword = "Admin12345";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    protected virtual int AuthPermitLimit => 1000;
    protected virtual int MaxFailedLogins => 1000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSetting values are visible to Program.cs while it builds the services.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-0123456789-abcdefghijklmnop");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Swagger:Enabled", "true");
        builder.UseSetting("RateLimiting:Auth:PermitLimit", AuthPermitLimit.ToString());
        builder.UseSetting("Security:LoginProtection:MaxFailedAttempts", MaxFailedLogins.ToString());
        builder.UseSetting("Seed:AdminUsername", AdminUsername);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
    }

    public Task InitializeAsync() => _postgres.StartAsync();

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    /// <summary>Registers a fresh user, logs in, and returns the tokens.</summary>
    public async Task<TokenResponse> RegisterAndLoginAsync(HttpClient client, string? username = null)
    {
        username ??= "user_" + Guid.NewGuid().ToString("N")[..12];
        const string password = "Passw0rd123";

        (await client.PostAsJsonAsync("/api/auth/register", new { username, password })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { username, password });
        login.EnsureSuccessStatusCode();
        return (await login.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    public HttpClient CreateClient(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }
}

/// <summary>Same API with low limits, to test brute-force protection.</summary>
public sealed class LowLimitApiFactory : ApiFactory
{
    protected override int AuthPermitLimit => 3;
    protected override int MaxFailedLogins => 3;
}
