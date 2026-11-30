using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Consoles.Discovery;

namespace PlayStationHub.Integrations.PlayStation.Ddp;

internal sealed class DdpDiscoveryClient(IDdpSocketFactory sockets, ILogger<DdpDiscoveryClient> logger) : IConsoleDiscoveryClient
{
    /// <summary>UDP may drop packets, so the search is repeated a few times during the scan.</summary>
    internal const int Attempts = 3;

    public async Task DiscoverAsync(TimeSpan duration, Func<DiscoveredConsole, Task> onFound, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onFound);

        var targets = sockets.BroadcastAddresses()
            .Append(IPAddress.Broadcast)
            .Distinct()
            .Select(address => new IPEndPoint(address, DdpProtocol.Ps5Port))
            .ToList();

        using var socket = sockets.Open();
        using var window = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        window.CancelAfter(duration);

        var sending = SendSearchesAsync(socket, targets, duration / Attempts, window);
        try
        {
            while (true)
            {
                var (datagram, sender) = await socket.ReceiveAsync(window.Token).ConfigureAwait(false);
                if (DdpProtocol.ParseResponse(datagram, sender.Address) is { } console)
                {
                    await onFound(console).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The scan window elapsed (or sending gave up, which is rethrown below).
        }
        catch (SocketException exception)
        {
            throw new ConsoleNetworkException("Falha ao receber respostas dos consoles na rede local.", exception);
        }
        finally
        {
            window.Cancel();
            await sending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        cancellationToken.ThrowIfCancellationRequested();
        await sending.ConfigureAwait(false);
    }

    private async Task SendSearchesAsync(IDdpSocket socket, List<IPEndPoint> targets, TimeSpan interval, CancellationTokenSource window)
    {
        var cancellationToken = window.Token;
        for (var attempt = 0; attempt < Attempts && !cancellationToken.IsCancellationRequested; attempt++)
        {
            var sent = 0;
            foreach (var target in targets)
            {
                try
                {
                    await socket.SendAsync(DdpProtocol.SearchRequest, target, cancellationToken).ConfigureAwait(false);
                    sent++;
                }
                catch (SocketException exception)
                {
                    // One unreachable network (e.g. a disconnected adapter) must not prevent searching the others.
                    logger.LogDebug(exception, "Discovery request to {Target} failed", target);
                }
            }

            if (sent == 0)
            {
                await window.CancelAsync().ConfigureAwait(false);
                throw new ConsoleNetworkException("Nenhuma interface de rede aceitou o pedido de descoberta. Verifique a conexão do computador com a rede local.");
            }

            try
            {
                await Task.Delay(interval, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
