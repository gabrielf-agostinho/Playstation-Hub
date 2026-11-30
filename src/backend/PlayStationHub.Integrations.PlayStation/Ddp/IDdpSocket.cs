using System.Net;

namespace PlayStationHub.Integrations.PlayStation.Ddp;

/// <summary>The UDP operations DDP needs; replaced by a fake in tests.</summary>
internal interface IDdpSocket : IDisposable
{
    ValueTask SendAsync(ReadOnlyMemory<byte> datagram, IPEndPoint target, CancellationToken cancellationToken);

    ValueTask<(byte[] Datagram, IPEndPoint Sender)> ReceiveAsync(CancellationToken cancellationToken);
}

/// <summary>Network access used to talk to consoles; replaced by a fake in tests.</summary>
internal interface IConsoleNetwork
{
    IDdpSocket Open();

    /// <summary>Sends one ICMP echo. Returns null when ping is not permitted for this process.</summary>
    Task<bool?> PingAsync(IPAddress address, TimeSpan timeout, CancellationToken cancellationToken);

    /// <summary>Broadcast addresses of every active IPv4 interface, so a scan reaches all attached networks.</summary>
    IReadOnlyList<IPAddress> BroadcastAddresses();
}
