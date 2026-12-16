using System.ComponentModel.DataAnnotations;
using InsuranceApp.Domain.Entities;
using InsuranceApp.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Shouldly;

namespace InsuranceApp.UnitTests.Security;

public class PasswordHasherTests
{
    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void Hash_is_salted_and_verifies()
    {
        var a = _hasher.Hash("Passw0rd123");
        var b = _hasher.Hash("Passw0rd123");

        a.ShouldNotBe(b); // random salt
        a.ShouldNotContain("Passw0rd123");
        _hasher.Verify("Passw0rd123", a).ShouldBeTrue();
        _hasher.Verify("wrong", a).ShouldBeFalse();
    }

    [Fact]
    public void Verify_with_null_hash_is_false() => _hasher.Verify("anything", null).ShouldBeFalse();
}

public class JwtTokenServiceTests
{
    private static readonly JwtOptions Options = new()
    {
        Issuer = "issuer", Audience = "audience", SigningKey = new string('s', 48), AccessTokenMinutes = 15
    };

    [Fact]
    public void Access_token_has_type_claims_and_expiry()
    {
        var service = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(Options));
        var user = new User("budi", "hash", Roles.Admin, DateTime.UtcNow);
        var now = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

        var token = service.CreateAccessToken(user, now);
        var jwt = new JsonWebToken(token.Token);

        jwt.Typ.ShouldBe(JwtTokenService.AccessTokenType);
        jwt.Issuer.ShouldBe("issuer");
        jwt.Audiences.ShouldContain("audience");
        jwt.Subject.ShouldBe(user.Id.ToString());
        jwt.GetClaim("role").Value.ShouldBe(Roles.Admin);
        jwt.ValidTo.ShouldBe(now.AddMinutes(15));
        token.ExpiresAt.ShouldBe(now.AddMinutes(15));
    }

    [Fact]
    public void Refresh_tokens_are_random_and_hash_is_stable()
    {
        var service = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(Options));

        var a = service.GenerateRefreshToken();
        var b = service.GenerateRefreshToken();

        a.ShouldNotBe(b);
        service.HashRefreshToken(a).ShouldBe(service.HashRefreshToken(a));
        service.HashRefreshToken(a).Length.ShouldBe(64);
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short-key")]
    public void Options_reject_short_signing_key(string key)
    {
        var options = new JwtOptions { Issuer = "i", Audience = "a", SigningKey = key };
        var results = new List<ValidationResult>();

        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true)
            .ShouldBeFalse();
    }
}
