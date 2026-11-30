using System.Net;
using System.Text;
using System.Threading.Channels;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Integrations.PlayStation.Ddp;

namespace PlayStationHub.UnitTests.Integrations;

public sealed class DdpConsoleProbeTests
{
    private const string Console = "192.168.1.40";

    [Fact]
    public async Task Answer_from_the_console_is_reported_without_pinging()
    {
        var network = new ScriptedNetwork(ping: true);
        network.Respond(DdpProtocolTests.StandbyResponse, Console);

        var result = await new DdpConsoleProbe(network).ProbeAsync(Console, TestContext.Current.CancellationToken);

        Assert.Equal(ConsolePowerState.Standby, result.PowerState);
        Assert.Equal("1A2B3C4D5E6F", result.HostId);
        Assert.Null(result.AnsweredPing);
        Assert.Equal(0, network.Pings);
    }

    [Fact]
    public async Task Answers_from_other_addresses_are_ignored_and_ping_decides_reachability()
    {
        var network = new ScriptedNetwork(ping: false);
        network.Respond(DdpProtocolTests.AwakeResponse, "192.168.1.99");

        var result = await new DdpConsoleProbe(network).ProbeAsync(Console, TestContext.Current.CancellationToken);

        Assert.Null(result.PowerState);
        Assert.False(result.AnsweredPing);
        Assert.Equal(DdpConsoleProbe.Attempts, network.Sent);
        Assert.Equal(1, network.Pings);
    }

    private sealed class ScriptedNetwork(bool? ping) : IConsoleNetwork, IDdpSocket
    {
        private readonly Channel<(byte[], IPEndPoint)> _incoming = Channel.CreateUnbounded<(byte[], IPEndPoint)>();

        public int Sent { get; private set; }

        public int Pings { get; private set; }

        public void Respond(string datagram, string from) =>
            _incoming.Writer.TryWrite((Encoding.ASCII.GetBytes(datagram), new IPEndPoint(IPAddress.Parse(from), 9302)));

        public IDdpSocket Open() => this;

        public IReadOnlyList<IPAddress> BroadcastAddresses() => [];

        public Task<bool?> PingAsync(IPAddress address, TimeSpan timeout, CancellationToken cancellationToken)
        {
            Pings++;
            return Task.FromResult(ping);
        }

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, IPEndPoint target, CancellationToken cancellationToken)
        {
            Sent++;
            return ValueTask.CompletedTask;
        }

        public ValueTask<(byte[] Datagram, IPEndPoint Sender)> ReceiveAsync(CancellationToken cancellationToken) =>
            _incoming.Reader.ReadAsync(cancellationToken);

        public void Dispose()
        {
        }
    }
}
