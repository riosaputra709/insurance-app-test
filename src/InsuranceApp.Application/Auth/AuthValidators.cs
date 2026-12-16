using FluentValidation;

namespace InsuranceApp.Application.Auth;

public static class CredentialRules
{
    public const int UsernameMinLength = 3;
    public const int UsernameMaxLength = 50;
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 128;

    public const string UsernamePattern = "^[A-Za-z0-9._-]+$";
}

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Username)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Username is required.")
            .Length(CredentialRules.UsernameMinLength, CredentialRules.UsernameMaxLength)
                .WithMessage($"Username must be {CredentialRules.UsernameMinLength} to {CredentialRules.UsernameMaxLength} characters.")
            .Matches(CredentialRules.UsernamePattern)
                .WithMessage("Username may contain only letters, digits, dot, underscore, or hyphen.");

        RuleFor(x => x.Password)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Password is required.")
            .Length(CredentialRules.PasswordMinLength, CredentialRules.PasswordMaxLength)
                .WithMessage($"Password must be {CredentialRules.PasswordMinLength} to {CredentialRules.PasswordMaxLength} characters.")
            .Must(p => p!.Any(char.IsLetter)).WithMessage("Password must contain at least one letter.")
            .Must(p => p!.Any(char.IsDigit)).WithMessage("Password must contain at least one digit.");
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().WithMessage("Username is required.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Password is required.");
    }
}

public sealed class RefreshTokenRequestValidator : AbstractValidator<RefreshTokenRequest>
{
    public RefreshTokenRequestValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty().WithMessage("Refresh token is required.");
    }
}
