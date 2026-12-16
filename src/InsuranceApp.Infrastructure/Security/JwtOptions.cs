using System.ComponentModel.DataAnnotations;
using System.Text;

namespace InsuranceApp.Infrastructure.Security;

public class JwtOptions : IValidatableObject
{
    public const string SectionName = "Jwt";
    public const int MinSigningKeyBytes = 32; // 256 bits for HMAC-SHA256

    [Required] public string Issuer { get; set; } = string.Empty;
    [Required] public string Audience { get; set; } = string.Empty;

    /// <summary>Read from environment (Jwt__SigningKey). Never commit a real value.</summary>
    [Required] public string SigningKey { get; set; } = string.Empty;

    [Range(1, 60)] public int AccessTokenMinutes { get; set; } = 15;
    [Range(1, 30)] public int RefreshTokenDays { get; set; } = 7;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Encoding.UTF8.GetByteCount(SigningKey) < MinSigningKeyBytes)
            yield return new ValidationResult(
                $"Jwt:SigningKey must be at least {MinSigningKeyBytes} bytes.", [nameof(SigningKey)]);
    }
}
