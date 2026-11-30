using PlayStationHub.Domain.Common;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.Monitoring;

namespace PlayStationHub.UnitTests.Domain;

public sealed class ConsoleStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);
    private const string HostId = "1A2B3C4D5E6F";

    private static GameConsole Console() => GameConsole.Register("PS5", "192.168.1.40", null, HostId, Now);

    private static ConsoleCheck Check(ConsolePowerState? state = null, string? hostId = HostId, bool? ping = null, int seconds = 0) =>
        new(Now.AddSeconds(seconds), state, state is null ? null : hostId, ping);

    [Fact]
    public void Never_checked_is_unknown()
    {
        var console = Console();

        Assert.Equal(ConsoleState.Unknown, console.StateAt(Now, Window));
        Assert.Equal(NetworkReachability.Unknown, console.Reachability);
        Assert.Null(console.LastCheckedAt);
    }

    [Theory]
    [InlineData(ConsolePowerState.On, ConsoleState.Online)]
    [InlineData(ConsolePowerState.Standby, ConsoleState.Standby)]
    public void Discovery_answer_sets_state_and_last_seen(ConsolePowerState reported, ConsoleState expected)
    {
        var console = Console();

        var changed = console.RecordCheck(Check(reported));

        Assert.True(changed);
        Assert.Equal(expected, console.StateAt(Now, Window));
        Assert.Equal(NetworkReachability.Reachable, console.Reachability);
        Assert.Equal(Now, console.LastSeenAt);
        Assert.Equal(Now, console.StateChangedAt);
    }

    [Fact]
    public void Same_evidence_again_is_not_a_transition()
    {
        var console = Console();
        console.RecordCheck(Check(ConsolePowerState.On));

        var changed = console.RecordCheck(Check(ConsolePowerState.On, seconds: 30));

        Assert.False(changed);
        Assert.Equal(Now, console.StateChangedAt);
        Assert.Equal(Now.AddSeconds(30), console.LastCheckedAt);
    }

    [Fact]
    public void Nothing_answering_is_offline()
    {
        var console = Console();

        console.RecordCheck(Check(ping: false));

        Assert.Equal(ConsoleState.Offline, console.StateAt(Now, Window));
        Assert.Equal(NetworkReachability.Unreachable, console.Reachability);
        Assert.Null(console.LastSeenAt);
    }

    [Fact]
    public void Something_answering_ping_but_not_discovery_is_reachable_with_unknown_state()
    {
        var console = Console();

        console.RecordCheck(Check(ping: true));

        Assert.Equal(ConsoleState.Unknown, console.StateAt(Now, Window));
        Assert.Equal(NetworkReachability.Reachable, console.Reachability);
    }

    [Fact]
    public void Without_discovery_or_ping_nothing_is_inferred()
    {
        var console = Console();

        console.RecordCheck(Check(ping: null));

        Assert.Equal(ConsoleState.Unknown, console.StateAt(Now, Window));
        Assert.Equal(NetworkReachability.Unknown, console.Reachability);
    }

    [Fact]
    public void Another_console_at_the_address_is_not_trusted()
    {
        var console = Console();

        console.RecordCheck(Check(ConsolePowerState.On, hostId: "FFFFFFFFFFFF"));

        Assert.True(console.IdentityMismatch);
        Assert.Equal(ConsoleState.Unknown, console.StateAt(Now, Window));
        Assert.Equal(NetworkReachability.Reachable, console.Reachability);
        Assert.Null(console.LastSeenAt);
    }

    [Fact]
    public void Evidence_expires_into_stale_and_back()
    {
        var console = Console();
        console.RecordCheck(Check(ConsolePowerState.On));

        Assert.Equal(ConsoleState.Online, console.StateAt(Now + Window, Window));
        Assert.Equal(ConsoleState.Stale, console.StateAt(Now + Window + TimeSpan.FromSeconds(1), Window));
        Assert.Equal(ConsoleState.Online, console.LastKnownState);

        // Refreshing expired evidence with the same observation is not a transition.
        var changed = console.RecordCheck(Check(ConsolePowerState.On, seconds: 120));
        Assert.False(changed);
        Assert.Equal(ConsoleState.Online, console.StateAt(Now.AddSeconds(120), Window));
    }

    [Fact]
    public void Changing_the_address_discards_old_evidence()
    {
        var console = Console();
        console.RecordCheck(Check(ConsolePowerState.On));

        console.Update("PS5", "192.168.1.41", null, HostId, Now.AddMinutes(1));
        Assert.Equal(ConsoleState.Unknown, console.StateAt(Now.AddMinutes(1), Window));
        Assert.Null(console.LastCheckedAt);

        console.Update("PS5 renomeado", "192.168.1.41", null, HostId, Now.AddMinutes(2));
        Assert.Equal(Now.AddMinutes(1), console.StateChangedAt);
    }

    [Fact]
    public void Running_title_is_current_only_while_online_and_kept_as_last_activity()
    {
        var console = Console();

        console.RecordCheck(new ConsoleCheck(Now, ConsolePowerState.On, HostId, null, "Astro Bot", "PPSA01234_00"));
        Assert.Equal("Astro Bot", console.RunningAppName);
        Assert.Equal("PPSA01234_00", console.RunningAppTitleId);

        console.RecordCheck(new ConsoleCheck(Now.AddMinutes(30), ConsolePowerState.Standby, HostId, null, "Astro Bot", null));
        Assert.Null(console.RunningAppName);
        Assert.Equal("Astro Bot", console.LastActivityName);
        Assert.Equal(Now, console.LastActivityAt);
    }

    [Theory]
    [InlineData(14)]
    [InlineData(3601)]
    public void Monitoring_interval_has_bounds(int seconds)
    {
        var settings = MonitoringSettings.CreateDefault(Now);

        var error = Assert.Throws<DomainValidationException>(() => settings.Update(true, seconds, 30, Now));
        Assert.Equal(nameof(MonitoringSettings.IntervalSeconds), error.Field);
    }

    [Theory]
    [InlineData(true, 15, 60)]
    [InlineData(true, 120, 240)]
    [InlineData(false, 120, 60)]
    public void Freshness_window_covers_two_missed_checks(bool enabled, int interval, int expectedSeconds)
    {
        var settings = MonitoringSettings.CreateDefault(Now);

        settings.Update(enabled, interval, 30, Now);

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), settings.FreshnessWindow);
    }
}
