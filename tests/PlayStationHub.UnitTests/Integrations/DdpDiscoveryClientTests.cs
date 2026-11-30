using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Logging.Abstractions;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Integrations.PlayStation.Ddp;

namespace PlayStationHub.UnitTests.Integrations;

public sealed class DdpDiscoveryClientTests
{
    private static readonly IPAddress Lan = IPAddress.Parse("192.168.1.255");

    [Fact]
    public async Task Search_is_sent_to_every_network_and_responses_are_reported()
    {
        var socket = new FakeSocket();
        socket.Respond(DdpProtocolTests.AwakeResponse, "192.168.1.40");
        socket.Respond("not ddp", "192.168.1.41");
        var found = new List<DiscoveredConsole>();

        await CreateClient(socket).DiscoverAsync(TimeSpan.FromMilliseconds(300), c => { found.Add(c); return Task.CompletedTask; }, TestContext.Current.CancellationToken);

        Assert.Equal("192.168.1.40", Assert.Single(found).IpAddress);
        Assert.Contains(new IPEndPoint(Lan, 9302), socket.Sent);
        Assert.Contains(new IPEndPoint(IPAddress.Broadcast, 9302), socket.Sent);
        // Repeats depend on timer scheduling; every round must reach both networks and never exceed the limit.
        Assert.Equal(0, socket.Sent.Count % 2);
        Assert.InRange(socket.Sent.Count, 2, DdpDiscoveryClient.Attempts * 2);
        Assert.True(socket.Disposed);
    }

    [Fact]
    public async Task Fails_fast_when_no_network_accepts_the_request()
    {
        var socket = new FakeSocket { FailSends = true };
        var started = DateTime.UtcNow;

        await Assert.ThrowsAsync<ConsoleNetworkException>(() =>
            CreateClient(socket).DiscoverAsync(TimeSpan.FromSeconds(30), _ => Task.CompletedTask, TestContext.Current.CancellationToken));

        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Cancellation_stops_the_scan()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateClient(new FakeSocket()).DiscoverAsync(TimeSpan.FromSeconds(30), _ => Task.CompletedTask, cancellation.Token));
    }

    private static DdpDiscoveryClient CreateClient(FakeSocket socket) =>
        new(new FakeFactory(socket), NullLogger<DdpDiscoveryClient>.Instance);

    private sealed class FakeFactory(FakeSocket socket) : IConsoleNetwork
    {
        public IDdpSocket Open() => socket;

        public IReadOnlyList<IPAddress> BroadcastAddresses() => [Lan];

        public Task<bool?> PingAsync(IPAddress address, TimeSpan timeout, CancellationToken cancellationToken) => Task.FromResult<bool?>(null);
    }

    private sealed class FakeSocket : IDdpSocket
    {
        private readonly Channel<(byte[], IPEndPoint)> _incoming = Channel.CreateUnbounded<(byte[], IPEndPoint)>();

        public List<IPEndPoint> Sent { get; } = [];

        public bool FailSends { get; init; }

        public bool Disposed { get; private set; }

        public void Respond(string datagram, string from) =>
            _incoming.Writer.TryWrite((Encoding.ASCII.GetBytes(datagram), new IPEndPoint(IPAddress.Parse(from), 9302)));

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, IPEndPoint target, CancellationToken cancellationToken)
        {
            if (FailSends)
            {
                throw new SocketException((int)SocketError.NetworkUnreachable);
            }

            lock (Sent)
            {
                Sent.Add(target);
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask<(byte[] Datagram, IPEndPoint Sender)> ReceiveAsync(CancellationToken cancellationToken) =>
            _incoming.Reader.ReadAsync(cancellationToken);

        public void Dispose() => Disposed = true;
    }
}
