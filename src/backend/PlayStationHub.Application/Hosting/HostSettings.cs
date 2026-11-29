using System.Net;
using PlayStationHub.Application.Common;

namespace PlayStationHub.Application.Hosting;

/// <summary>
/// Settings read before the web host starts (listen address, port, TLS). They live in the config
/// directory instead of the database, so they can be fixed by hand if the hub becomes unreachable.
/// </summary>
public sealed record HostSettings(string ListenAddress, int Port, bool UseHttps)
{
    public const string DefaultListenAddress = "127.0.0.1";
    public const int DefaultPort = 5280;
    public const int MinimumPort = 1024;
    public const int MaximumPort = 65535;

    public static HostSettings Default { get; } = new(DefaultListenAddress, DefaultPort, UseHttps: false);

    public IPAddress ParsedListenAddress => IPAddress.Parse(ListenAddress);

    public bool IsLoopbackOnly => IPAddress.IsLoopback(ParsedListenAddress);

    public static HostSettings Create(string? listenAddress, int port, bool useHttps)
    {
        var address = listenAddress?.Trim() ?? string.Empty;
        if (!IPAddress.TryParse(address, out var parsed))
        {
            throw new RequestValidationException(nameof(ListenAddress), "Endereço de escuta inválido. Informe um endereço IPv4 ou IPv6, como 127.0.0.1 ou 0.0.0.0.");
        }

        if (port is < MinimumPort or > MaximumPort)
        {
            throw new RequestValidationException(nameof(Port), $"A porta deve estar entre {MinimumPort} e {MaximumPort}.");
        }

        return new HostSettings(parsed.ToString(), port, useHttps);
    }
}

public sealed record HostSettingsDto(
    string ListenAddress,
    int Port,
    bool UseHttps,
    bool IsLoopbackOnly,
    string ActiveListenAddress,
    int ActivePort,
    bool ActiveUseHttps,
    bool RestartRequired)
{
    public static HostSettingsDto From(HostSettings saved, HostSettings active) => new(
        saved.ListenAddress,
        saved.Port,
        saved.UseHttps,
        saved.IsLoopbackOnly,
        active.ListenAddress,
        active.Port,
        active.UseHttps,
        RestartRequired: saved != active);
}

public sealed record UpdateHostSettingsCommand(string ListenAddress, int Port, bool UseHttps);
