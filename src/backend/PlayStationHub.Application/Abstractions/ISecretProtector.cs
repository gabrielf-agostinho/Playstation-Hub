namespace PlayStationHub.Application.Abstractions;

/// <summary>Encrypts secrets before they are persisted; plaintext never reaches the database.</summary>
public interface ISecretProtector
{
    string Protect(ReadOnlySpan<byte> secret);

    byte[] Unprotect(string protectedSecret);
}
