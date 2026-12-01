using System.Text;
using System.Text.Json;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Infrastructure.Security;

/// <summary>
/// Fallback when no operating-system vault is available: secrets are encrypted with the hub's data-protection
/// keys and kept in one file readable only by the hub's user. Weaker than a vault — anyone who can read both the
/// file and the key ring can decrypt — which is why the hub tells the user when this store is in use.
/// </summary>
internal sealed class EncryptedFileSecretStore(string filePath, ISecretProtector protector, string reason) : ISecretStore, IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public SecretStoreKind Kind => SecretStoreKind.EncryptedFile;

    public void Dispose() => _gate.Dispose();

    public string Description { get; } = $"Arquivo cifrado no diretório de dados do hub ({reason})";

    public async Task<string?> GetAsync(string key, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await ReadAsync(cancellationToken).ConfigureAwait(false);
            return entries.TryGetValue(key, out var stored) ? Encoding.UTF8.GetString(protector.Unprotect(stored)) : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SetAsync(string key, string secret, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await ReadAsync(cancellationToken).ConfigureAwait(false);
            entries[key] = protector.Protect(Encoding.UTF8.GetBytes(secret));
            await WriteAsync(entries, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await ReadAsync(cancellationToken).ConfigureAwait(false);
            if (entries.Remove(key))
            {
                await WriteAsync(entries, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Dictionary<string, string>> ReadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        await using var stream = File.OpenRead(filePath);
        return await JsonSerializer.DeserializeAsync<Dictionary<string, string>>(stream, cancellationToken: cancellationToken).ConfigureAwait(false)
            ?? new Dictionary<string, string>(StringComparer.Ordinal);
    }

    private async Task WriteAsync(Dictionary<string, string> entries, CancellationToken cancellationToken)
    {
        // Written to a temporary file first so a crash never leaves a truncated store behind.
        var temporary = filePath + ".tmp";
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        await using (var stream = new FileStream(temporary, options))
        {
            await JsonSerializer.SerializeAsync(stream, entries, cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        File.Move(temporary, filePath, overwrite: true);
    }
}
