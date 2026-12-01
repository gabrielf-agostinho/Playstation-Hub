using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Infrastructure.Paths;
using PlayStationHub.Infrastructure.Security;

namespace PlayStationHub.UnitTests.Infrastructure;

public sealed class SecretStoreTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("pshub-secrets-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task Encrypted_file_store_round_trips_without_plaintext_on_disk()
    {
        var file = Path.Combine(_directory, "secrets.json");
        using var store = new EncryptedFileSecretStore(file, new ReversingProtector(), "teste");

        await store.SetAsync("psn.refresh", "super-secret-token", TestContext.Current.CancellationToken);
        await store.SetAsync("other", "x", TestContext.Current.CancellationToken);

        Assert.Equal("super-secret-token", await store.GetAsync("psn.refresh", TestContext.Current.CancellationToken));
        Assert.DoesNotContain("super-secret-token", await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken), StringComparison.Ordinal);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
        }

        await store.DeleteAsync("psn.refresh", TestContext.Current.CancellationToken);
        Assert.Null(await store.GetAsync("psn.refresh", TestContext.Current.CancellationToken));
        Assert.Equal("x", await store.GetAsync("other", TestContext.Current.CancellationToken));
        Assert.Equal(SecretStoreKind.EncryptedFile, store.Kind);
        Assert.Contains("teste", store.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_file_means_no_secrets()
    {
        using var store = new EncryptedFileSecretStore(Path.Combine(_directory, "none.json"), new ReversingProtector(), "teste");

        Assert.Null(await store.GetAsync("anything", TestContext.Current.CancellationToken));
        await store.DeleteAsync("anything", TestContext.Current.CancellationToken);
    }

    [Fact]
    public void Configuration_can_force_the_file_store()
    {
        var paths = HubPaths.Resolve(_ => _directory, AppContext.BaseDirectory, OperatingSystem.IsWindows(), _directory);

        var store = SecretStoreFactory.Create("file", paths, new ReversingProtector(), NullLogger.Instance);

        Assert.Equal(SecretStoreKind.EncryptedFile, store.Kind);
        Assert.Contains("configuração", store.Description, StringComparison.Ordinal);
    }

    /// <summary>
    /// Exercises the real Secret Service. Opt-in (PSHUB_TEST_OS_VAULT=1) because it writes — and then removes —
    /// a temporary item in the developer's login keyring.
    /// </summary>
    [Fact]
    public async Task Operating_system_vault_round_trips_when_available()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("PSHUB_TEST_OS_VAULT") == "1", "Set PSHUB_TEST_OS_VAULT=1 to test against the real Secret Service.");

        using var store = LibSecretStore.TryCreate(out var reason);
        Assert.True(store is not null, reason);
        var key = $"test-{Guid.NewGuid():N}";
        try
        {
            await store.SetAsync(key, "valor-de-teste", TestContext.Current.CancellationToken);
            Assert.Equal("valor-de-teste", await store.GetAsync(key, TestContext.Current.CancellationToken));
        }
        finally
        {
            await store.DeleteAsync(key, TestContext.Current.CancellationToken);
        }

        Assert.Null(await store.GetAsync(key, TestContext.Current.CancellationToken));
    }

    /// <summary>Not encryption: only proves the store hands values to the protector instead of writing them raw.</summary>
    private sealed class ReversingProtector : ISecretProtector
    {
        public string Protect(ReadOnlySpan<byte> secret) => Convert.ToBase64String([.. secret.ToArray().Reverse()]);

        public byte[] Unprotect(string protectedSecret) => [.. Convert.FromBase64String(protectedSecret).Reverse()];
    }
}
