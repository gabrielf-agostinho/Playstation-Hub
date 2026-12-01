using PlayStationHub.Application.Consoles;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Application.Hosting;
using PlayStationHub.Application.Monitoring;
using PlayStationHub.Application.Preferences;
using PlayStationHub.Application.Psn;
using PlayStationHub.Application.RemotePlay;
using PlayStationHub.Application.Sync;

namespace PlayStationHub.Api.Realtime;

/// <summary>Server-to-client messages of the events hub. Method names are the wire contract with the frontend.</summary>
public interface IEventsClient
{
    Task PreferencesChanged(PreferencesDto preferences);

    Task HostSettingsChanged(HostSettingsDto settings);

    Task ConsoleAdded(ConsoleDto console);

    Task ConsoleUpdated(ConsoleDto console);

    Task ConsoleRemoved(Guid consoleId);

    Task ConsoleStatusChanged(ConsoleDto console);

    Task MonitoringSettingsChanged(MonitoringSettingsDto settings);

    Task RemotePlaySessionChanged(RemotePlaySessionDto session);

    Task RemotePlaySettingsChanged(RemotePlaySettingsDto settings);

    Task PsnAccountChanged(PsnAccountDto? account);

    Task GamesChanged();

    Task PsnSyncChanged(PsnSyncSnapshot sync);

    Task TrophiesChanged();

    Task DiscoveryChanged(DiscoverySnapshot discovery);

    Task ConnectedClientsChanged(int count);

    Task ServerStopping();
}
