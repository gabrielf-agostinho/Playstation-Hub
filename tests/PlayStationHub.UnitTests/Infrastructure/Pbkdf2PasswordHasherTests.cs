using PlayStationHub.Infrastructure.Security;

namespace PlayStationHub.UnitTests.Infrastructure;

public sealed class Pbkdf2PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new(iterations: 1_000);

    [Fact]
    public void Verify_accepts_the_original_password()
    {
        var hash = _hasher.Hash("correct horse battery");

        Assert.True(_hasher.Verify("correct horse battery", hash));
        Assert.False(_hasher.Verify("correct horse batterY", hash));
    }

    [Fact]
    public void Hash_uses_a_random_salt()
    {
        Assert.NotEqual(_hasher.Hash("same password"), _hasher.Hash("same password"));
    }

    [Fact]
    public void Hash_never_contains_the_password()
    {
        Assert.DoesNotContain("plain-secret", _hasher.Hash("plain-secret"), StringComparison.Ordinal);
    }

    [Fact]
    public void Verify_honours_iteration_count_stored_in_hash()
    {
        var hash = new Pbkdf2PasswordHasher(iterations: 2_000).Hash("password123");

        Assert.StartsWith("pbkdf2-sha256$2000$", hash, StringComparison.Ordinal);
        Assert.True(_hasher.Verify("password123", hash));
    }

    [Fact]
    public void Verify_rejects_unknown_format()
    {
        Assert.Throws<FormatException>(() => _hasher.Verify("password", "md5$abc"));
    }
}
