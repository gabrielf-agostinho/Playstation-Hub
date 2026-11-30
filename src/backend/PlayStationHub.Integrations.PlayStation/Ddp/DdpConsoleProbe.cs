using System.Net;
using System.Net.Sockets;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Consoles.Discovery;

namespace PlayStationHub.Integrations.PlayStation.Ddp;

/// <summary>
/// Asks one address over DDP; when nothing answers, falls back to ICMP to tell "nothing on the network"
/// apart from "something there that is not answering as a console".
/// </summary>
internal sealed class DdpConsoleProbe(IConsoleNetwork network) : IConsoleProbe
{
    internal static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(1);
    internal const int Attempts = 3;

    public async Task<ProbeResult> ProbeAsync(string ipAddress, CancellationToken cancellationToken)
    {
        var address = IPAddress.Parse(ipAddress);
        var target = new IPEndPoint(address, DdpProtocol.Ps5Port);

        using (var socket = network.Open())
        {
            for (var attempt = 0; attempt < Attempts; attempt++)
            {
                if (await AskAsync(socket, target, cancellationToken).ConfigureAwait(false) is { } answer)
                {
                    return new ProbeResult(answer.PowerState, answer.HostId, AnsweredPing: null, answer.RunningAppName, answer.RunningAppTitleId);
                }
            }
        }

        return new ProbeResult(null, null, await network.PingAsync(address, AttemptTimeout, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<DiscoveredConsole?> AskAsync(IDdpSocket socket, IPEndPoint target, CancellationToken cancellationToken)
    {
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attempt.CancelAfter(AttemptTimeout);
        try
        {
            await socket.SendAsync(DdpProtocol.SearchRequest, target, attempt.Token).ConfigureAwait(false);
            while (true)
            {
                var (datagram, sender) = await socket.ReceiveAsync(attempt.Token).ConfigureAwait(false);
                // Late answers from other consoles (e.g. after a broadcast scan) must not count for this address.
                if (sender.Address.MapToIPv4().Equals(target.Address)
                    && DdpProtocol.ParseResponse(datagram, sender.Address) is { } answer)
                {
                    return answer;
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (SocketException exception)
        {
            throw new ConsoleNetworkException("Não foi possível enviar a verificação para o console.", exception);
        }
    }
}
