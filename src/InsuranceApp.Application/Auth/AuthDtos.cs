namespace InsuranceApp.Application.Auth;

public sealed record RegisterRequest(string? Username, string? Password);

public sealed record RegisterResponse(Guid Id, string Username);

public sealed record LoginRequest(string? Username, string? Password);

public sealed record RefreshTokenRequest(string? RefreshToken);

public sealed record TokenResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    string TokenType = "Bearer");
