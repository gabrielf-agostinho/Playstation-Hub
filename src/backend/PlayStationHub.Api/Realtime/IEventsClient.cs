using PlayStationHub.Application.Hosting;
using PlayStationHub.Application.Preferences;

namespace PlayStationHub.Api.Realtime;

/// <summary>Server-to-client messages of the events hub. Method names are the wire contract with the frontend.</summary>
public interface IEventsClient
{
    Task PreferencesChanged(PreferencesDto preferences);

    Task HostSettingsChanged(HostSettingsDto settings);

    Task ConnectedClientsChanged(int count);

    Task ServerStopping();
}
