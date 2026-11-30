using Microsoft.AspNetCore.DataProtection;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Api.Security;

/// <summary>
/// Encrypts secrets with ASP.NET Core Data Protection, whose key ring lives in the hub's data directory,
/// separate from the database. Moving to the operating system's credential vault is planned (issue #18).
/// </summary>
internal sealed class DataProtectionSecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("PlayStationHub.Secrets.v1");

    public string Protect(ReadOnlySpan<byte> secret) => Convert.ToBase64String(_protector.Protect(secret.ToArray()));

    public byte[] Unprotect(string protectedSecret) => _protector.Unprotect(Convert.FromBase64String(protectedSecret));
}
