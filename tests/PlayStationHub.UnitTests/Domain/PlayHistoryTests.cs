using PlayStationHub.Application.Sync;
using PlayStationHub.Domain.Common;
using PlayStationHub.Domain.Games;
using PlayStationHub.Domain.Psn;
using PlayStationHub.Integrations.Psn;

namespace PlayStationHub.UnitTests.Domain;

public sealed class PlayHistoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);

    private static PsnGameData Psn(string name, TimeSpan? time) =>
        new("PPSA01325_00", name, GamePlatform.Ps5, time, 3, Now.AddDays(-10), Now.AddHours(-1));

    [Fact]
    public void Manual_entry_keeps_what_the_user_chose_and_reports_added_play_time()
    {
        var game = Game.AddManual("Meu Astro Bot", null, GamePlatform.Ps4, "Favoritos", Now);

        Assert.Null(game.ApplyPsn(Psn("ASTRO BOT", TimeSpan.FromHours(10)), "cover.png", Now));
        var added = game.ApplyPsn(Psn("ASTRO BOT", TimeSpan.FromHours(12)), "other.png", Now.AddHours(6));

        Assert.Equal(TimeSpan.FromHours(2), added);
        Assert.Equal("Meu Astro Bot", game.Title);
        Assert.Equal(GamePlatform.Ps4, game.Platform);
        Assert.Equal("Favoritos", game.Category);
        Assert.Equal("PPSA01325_00", game.TitleId);
        Assert.Equal("cover.png", game.CoverImageId);
        Assert.Equal(Now.AddHours(-1), game.LastPlayedAt);
    }

    [Fact]
    public void Psn_entry_follows_the_psn()
    {
        var game = Game.FromPsn(Psn("ASTRO BOT", TimeSpan.FromHours(1)), null, Now);

        game.ApplyPsn(Psn("Astro Bot", TimeSpan.FromHours(1)), null, Now);

        Assert.Equal("Astro Bot", game.Title);
        Assert.Equal(GameSource.Psn, game.Source);
    }

    [Fact]
    public void Observed_session_ends_at_the_last_observation()
    {
        var session = PlaySession.Observed(Guid.NewGuid(), null, "PPSA01325_00", "Astro Bot", remotePlay: true, Now);
        session.StillRunning(Now.AddMinutes(30));

        session.Close();

        Assert.False(session.IsOpen);
        Assert.Equal(PlaySource.RemotePlay, session.Source);
        Assert.Equal(Now.AddMinutes(30), session.EndedAt);
        Assert.Equal(TimeSpan.FromMinutes(30), session.Duration);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1441)]
    public void Manual_session_needs_a_plausible_duration(int minutes) =>
        Assert.Throws<DomainValidationException>(() => PlaySession.Manual(Guid.NewGuid(), "Jogo", Now.AddHours(-2), TimeSpan.FromMinutes(minutes), Now));

    [Fact]
    public void Manual_session_cannot_start_in_the_future() =>
        Assert.Throws<DomainValidationException>(() => PlaySession.Manual(Guid.NewGuid(), "Jogo", Now.AddHours(1), TimeSpan.FromMinutes(30), Now));

    [Theory]
    [InlineData("PT228H56M33S", 228 * 3600 + 56 * 60 + 33)]
    [InlineData("PT45M", 45 * 60)]
    [InlineData("P1DT2H", 26 * 3600)]
    public void Psn_play_duration_is_parsed(string value, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), PsnClient.Duration(value));

    [Theory]
    [InlineData("ps5_native_game", GamePlatform.Ps5)]
    [InlineData("ps4_game", GamePlatform.Ps4)]
    [InlineData("pspc_game", GamePlatform.Pc)]
    [InlineData("unknown", GamePlatform.Other)]
    public void Psn_category_maps_to_platform(string category, GamePlatform expected) =>
        Assert.Equal(expected, PsnLibrarySyncStep.PlatformOf(category));

    [Fact]
    public void Periodic_sync_is_due_after_the_interval_or_when_a_pause_ends()
    {
        var account = PsnAccount.Connect(new PsnProfileData("Jogador", null, false, null, null, null, null), null, Now);

        Assert.True(PsnSyncService.IsPeriodicSyncDue(account, PsnSyncSnapshot.Idle, Now));
        account.LibrarySynced(Now);
        Assert.False(PsnSyncService.IsPeriodicSyncDue(account, PsnSyncSnapshot.Idle, Now.AddHours(5)));
        Assert.True(PsnSyncService.IsPeriodicSyncDue(account, PsnSyncSnapshot.Idle, Now.AddHours(6)));

        var paused = PsnSyncSnapshot.Idle with { Status = PsnSyncStatus.Paused, RetryAt = Now.AddMinutes(10) };
        Assert.False(PsnSyncService.IsPeriodicSyncDue(account, paused, Now.AddMinutes(5)));
        Assert.True(PsnSyncService.IsPeriodicSyncDue(account, paused, Now.AddMinutes(10)));
        Assert.False(PsnSyncService.IsPeriodicSyncDue(account, PsnSyncSnapshot.Idle with { Status = PsnSyncStatus.Running }, Now.AddDays(1)));
    }
}
