using PlayStationHub.Application.RemotePlay;
using PlayStationHub.Domain.Common;
using PlayStationHub.Domain.RemotePlay;

namespace PlayStationHub.UnitTests.Domain;

public sealed class RemotePlaySessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Session_goes_from_starting_to_active_to_ended()
    {
        var session = RemotePlaySession.Start(Guid.NewGuid(), "Chiaki-ng (Flatpak)", 1234, Now, Now);
        Assert.True(session.IsOpen);
        Assert.Equal(RemotePlaySessionState.Starting, session.State);

        session.MarkActive();
        session.Finish(RemotePlaySessionState.Ended, 0, null, Now.AddMinutes(42));

        Assert.False(session.IsOpen);
        Assert.Equal(TimeSpan.FromMinutes(42), session.Duration);
        Assert.Throws<DomainValidationException>(() => session.Finish(RemotePlaySessionState.Failed, 1, null, Now));
    }

    [Fact]
    public void Only_final_states_can_finish_a_session()
    {
        var session = RemotePlaySession.Start(Guid.NewGuid(), "Chiaki-ng", 1, Now, Now);

        Assert.Throws<ArgumentOutOfRangeException>(() => session.Finish(RemotePlaySessionState.Active, null, null, Now));
    }

    [Fact]
    public void Custom_executable_must_be_an_absolute_path()
    {
        var settings = RemotePlaySettings.CreateDefault(Now);

        Assert.Throws<DomainValidationException>(() => settings.Update("chiaki", RemotePlayWindowMode.Window, Now));
        settings.Update("  ", RemotePlayWindowMode.Zoom, Now);
        Assert.Null(settings.CustomExecutablePath);
        Assert.Equal(RemotePlayWindowMode.Zoom, settings.WindowMode);
    }

    [Theory]
    [InlineData(1, "No configuration found for 'PS5-123'", "não encontrou o registro")]
    [InlineData(1, "qt.qpa.xcb: could not connect to display", "sessão gráfica")]
    [InlineData(0, "[I] Session ended", "logo após iniciar")]
    [InlineData(139, "", "código 139")]
    public void Client_output_becomes_an_actionable_message(int exitCode, string line, string expected) =>
        Assert.Contains(expected, RemotePlayErrors.Describe(exitCode, [line]));
}
