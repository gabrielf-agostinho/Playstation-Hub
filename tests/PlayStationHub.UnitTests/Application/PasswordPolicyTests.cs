using PlayStationHub.Application.Common;
using PlayStationHub.Application.Security;

namespace PlayStationHub.UnitTests.Application;

public sealed class PasswordPolicyTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("        ")]
    public void Rejects_weak_passwords(string? password)
    {
        Assert.Throws<RequestValidationException>(() => PasswordPolicy.EnsureValid(password, "password"));
    }

    [Fact]
    public void Rejects_overly_long_passwords()
    {
        Assert.Throws<RequestValidationException>(() =>
            PasswordPolicy.EnsureValid(new string('a', PasswordPolicy.MaximumLength + 1), "password"));
    }

    [Fact]
    public void Accepts_password_at_minimum_length()
    {
        PasswordPolicy.EnsureValid(new string('a', PasswordPolicy.MinimumLength), "password");
    }
}
