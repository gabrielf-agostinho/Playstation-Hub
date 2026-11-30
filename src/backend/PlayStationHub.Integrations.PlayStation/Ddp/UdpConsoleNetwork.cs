using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Consoles.Discovery;

namespace PlayStationHub.Integrations.PlayStation.Ddp;

internal sealed class UdpConsoleNetwork(ILogger<UdpConsoleNetwork> logger) : IConsoleNetwork
{
    public IDdpSocket Open()
    {
        try
        {
            var client = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
            return new UdpDdpSocket(client);
        }
        catch (SocketException exception)
        {
            throw new ConsoleNetworkException("Não foi possível abrir um socket UDP para falar com o console.", exception);
        }
    }

    public async Task<bool?> PingAsync(IPAddress address, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var ping = new Ping();
        try
        {
            var reply = await ping.SendPingAsync(address, timeout, cancellationToken: cancellationToken).ConfigureAwait(false);
            return reply.Status == IPStatus.Success;
        }
        catch (PingException exception)
        {
            // ICMP may be forbidden for unprivileged processes; then reachability is simply not known.
            logger.LogDebug(exception, "Ping to {Address} is not available", address);
            return null;
        }
    }

    public IReadOnlyList<IPAddress> BroadcastAddresses()
    {
        var addresses = new HashSet<IPAddress>();
        foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (networkInterface.OperationalStatus != OperationalStatus.Up
                || networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            foreach (var unicast in networkInterface.GetIPProperties().UnicastAddresses)
            {
                if (unicast.Address.AddressFamily == AddressFamily.InterNetwork && unicast.PrefixLength is > 0 and < 31)
                {
                    addresses.Add(Broadcast(unicast.Address, unicast.PrefixLength));
                }
            }
        }

        return [.. addresses];
    }

    internal static IPAddress Broadcast(IPAddress address, int prefixLength)
    {
        var bytes = address.GetAddressBytes();
        var value = (uint)(bytes[0] << 24 | bytes[1] << 16 | bytes[2] << 8 | bytes[3]);
        var broadcast = value | (uint.MaxValue >> prefixLength);
        return new IPAddress([(byte)(broadcast >> 24), (byte)(broadcast >> 16), (byte)(broadcast >> 8), (byte)broadcast]);
    }

    private sealed class UdpDdpSocket(UdpClient client) : IDdpSocket
    {
        public async ValueTask SendAsync(ReadOnlyMemory<byte> datagram, IPEndPoint target, CancellationToken cancellationToken) =>
            await client.SendAsync(datagram, target, cancellationToken).ConfigureAwait(false);

        public async ValueTask<(byte[] Datagram, IPEndPoint Sender)> ReceiveAsync(CancellationToken cancellationToken)
        {
            var result = await client.ReceiveAsync(cancellationToken).ConfigureAwait(false);
            return (result.Buffer, result.RemoteEndPoint);
        }

        public void Dispose() => client.Dispose();
    }
}
