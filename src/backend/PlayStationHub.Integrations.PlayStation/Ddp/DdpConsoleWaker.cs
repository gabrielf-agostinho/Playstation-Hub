using System.Net;
using System.Net.Sockets;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Consoles.Discovery;

namespace PlayStationHub.Integrations.PlayStation.Ddp;

internal sealed class DdpConsoleWaker(IConsoleNetwork network) : IConsoleWaker
{
    public async Task SendWakeAsync(string ipAddress, ulong credential, CancellationToken cancellationToken)
    {
        using var socket = network.Open();
        try
        {
            await socket.SendAsync(DdpProtocol.WakeRequest(credential), new IPEndPoint(IPAddress.Parse(ipAddress), DdpProtocol.Ps5Port), cancellationToken).ConfigureAwait(false);
        }
        catch (SocketException exception)
        {
            throw new ConsoleNetworkException("Não foi possível enviar o pedido para despertar o console.", exception);
        }
    }
}
