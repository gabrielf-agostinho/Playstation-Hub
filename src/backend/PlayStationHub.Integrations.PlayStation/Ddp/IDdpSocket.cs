using System.Net;

namespace PlayStationHub.Integrations.PlayStation.Ddp;

/// <summary>The UDP operations DDP needs; replaced by a fake in tests.</summary>
internal interface IDdpSocket : IDisposable
{
    ValueTask SendAsync(ReadOnlyMemory<byte> datagram, IPEndPoint target, CancellationToken cancellationToken);

    ValueTask<(byte[] Datagram, IPEndPoint Sender)> ReceiveAsync(CancellationToken cancellationToken);
}

internal interface IDdpSocketFactory
{
    IDdpSocket Open();

    /// <summary>Broadcast addresses of every active IPv4 interface, so a scan reaches all attached networks.</summary>
    IReadOnlyList<IPAddress> BroadcastAddresses();
}
