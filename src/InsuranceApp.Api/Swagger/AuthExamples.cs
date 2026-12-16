using InsuranceApp.Application.Auth;
using Swashbuckle.AspNetCore.Filters;

namespace InsuranceApp.Api.Swagger;

public sealed class RegisterRequestExample : IExamplesProvider<RegisterRequest>
{
    public RegisterRequest GetExamples() => new("budi.santoso", "Passw0rd123");
}

public sealed class RegisterResponseExample : IExamplesProvider<RegisterResponse>
{
    public RegisterResponse GetExamples() => new(Guid.Parse("3f2b8c1e-5d4a-4e8b-9c7d-1a2b3c4d5e6f"), "budi.santoso");
}

public sealed class LoginRequestExample : IExamplesProvider<LoginRequest>
{
    public LoginRequest GetExamples() => new("budi.santoso", "Passw0rd123");
}

public sealed class RefreshTokenRequestExample : IExamplesProvider<RefreshTokenRequest>
{
    public RefreshTokenRequest GetExamples() => new("q8Zt0bY3...opaque-refresh-token...Xk2");
}

public sealed class TokenResponseExample : IExamplesProvider<TokenResponse>
{
    public TokenResponse GetExamples() => new(
        "eyJhbGciOiJIUzI1NiIsInR5cCI6ImF0K2p3dCJ9...",
        new DateTime(2026, 12, 8, 10, 30, 30, DateTimeKind.Utc),
        "q8Zt0bY3...opaque-refresh-token...Xk2",
        new DateTime(2026, 12, 15, 10, 15, 30, DateTimeKind.Utc));
}
