using PlayStationHub.Domain.Common;

namespace PlayStationHub.Domain.Consoles;

/// <summary>A PlayStation console the hub knows about.</summary>
public sealed class GameConsole
{
    public const int NameMaxLength = 40;

    private GameConsole()
    {
        Name = string.Empty;
        IpAddress = string.Empty;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    /// <summary>IPv4 address in dotted notation. Discovery and wake (DDP) only work over IPv4.</summary>
    public string IpAddress { get; private set; }

    /// <summary>Normalized as <c>AA:BB:CC:DD:EE:FF</c>; optional.</summary>
    public string? MacAddress { get; private set; }

    /// <summary>The console's DDP <c>host-id</c> (12 uppercase hex digits); optional.</summary>
    public string? HostId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static GameConsole Register(string name, string ipAddress, string? macAddress, string? hostId, DateTimeOffset now)
    {
        var console = new GameConsole
        {
            Id = Guid.CreateVersion7(now),
            CreatedAt = now,
        };
        console.Update(name, ipAddress, macAddress, hostId, now);
        return console;
    }

    public void Update(string name, string ipAddress, string? macAddress, string? hostId, DateTimeOffset now)
    {
        Name = NormalizeName(name);
        IpAddress = ConsoleIdentifiers.NormalizeIpAddress(ipAddress);
        MacAddress = ConsoleIdentifiers.NormalizeMacAddress(macAddress);
        HostId = ConsoleIdentifiers.NormalizeHostId(hostId);
        UpdatedAt = now;
    }

    private static string NormalizeName(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainValidationException(nameof(Name), "O nome do console é obrigatório.");
        }

        if (trimmed.Length > NameMaxLength)
        {
            throw new DomainValidationException(nameof(Name), $"O nome do console deve ter no máximo {NameMaxLength} caracteres.");
        }

        return trimmed;
    }
}
