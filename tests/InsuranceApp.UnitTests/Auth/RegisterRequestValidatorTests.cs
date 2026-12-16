using InsuranceApp.Application.Auth;
using Shouldly;

namespace InsuranceApp.UnitTests.Auth;

public class RegisterRequestValidatorTests
{
    private readonly RegisterRequestValidator _validator = new();

    [Theory]
    [InlineData("abc")]
    [InlineData("budi.santoso")]
    [InlineData("user_01-x")]
    public void Valid_usernames(string username) =>
        _validator.Validate(new RegisterRequest(username, "Passw0rd")).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("has space")]
    [InlineData("budi@mail")]
    [InlineData("ünïcode")]
    public void Invalid_usernames(string username) =>
        _validator.Validate(new RegisterRequest(username, "Passw0rd")).IsValid.ShouldBeFalse();

    [Fact]
    public void Username_longer_than_50_is_invalid() =>
        _validator.Validate(new RegisterRequest(new string('a', 51), "Passw0rd")).IsValid.ShouldBeFalse();

    [Theory]
    [InlineData("Passw0rd")]
    [InlineData("a1234567")]
    public void Valid_passwords(string password) =>
        _validator.Validate(new RegisterRequest("budi", password)).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData("Pass1")]          // too short
    [InlineData("password")]       // no digit
    [InlineData("12345678")]       // no letter
    public void Weak_passwords(string password) =>
        _validator.Validate(new RegisterRequest("budi", password)).IsValid.ShouldBeFalse();

    [Fact]
    public void Password_longer_than_128_is_invalid() =>
        _validator.Validate(new RegisterRequest("budi", "a1" + new string('x', 127))).IsValid.ShouldBeFalse();
}
