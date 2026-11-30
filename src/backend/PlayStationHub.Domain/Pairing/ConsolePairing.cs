using PlayStationHub.Domain.Common;

namespace PlayStationHub.Domain.Pairing;

public enum PairingSource
{
    ChiakiNg = 0,
}

/// <summary>
/// Remote Play registration keys of a console. The keys are stored only in protected (encrypted) form;
/// the domain treats them as opaque values.
/// </summary>
public sealed class ConsolePairing
{
    private ConsolePairing()
    {
        ProtectedRegistKey = string.Empty;
        ProtectedRpKey = string.Empty;
    }

    public PairingSource Source { get; private set; }

    public string ProtectedRegistKey { get; private set; }

    public string ProtectedRpKey { get; private set; }

    public uint RpKeyType { get; private set; }

    public DateTimeOffset PairedAt { get; private set; }

    public static ConsolePairing Create(PairingSource source, string protectedRegistKey, string protectedRpKey, uint rpKeyType, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(protectedRegistKey) || string.IsNullOrEmpty(protectedRpKey))
        {
            throw new DomainValidationException("Pairing", "As chaves de pareamento estão incompletas.");
        }

        return new ConsolePairing
        {
            Source = source,
            ProtectedRegistKey = protectedRegistKey,
            ProtectedRpKey = protectedRpKey,
            RpKeyType = rpKeyType,
            PairedAt = now,
        };
    }
}
