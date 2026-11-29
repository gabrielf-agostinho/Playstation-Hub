using Microsoft.AspNetCore.SignalR;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Hosting;
using PlayStationHub.Application.Preferences;

namespace PlayStationHub.Api.Realtime;

internal sealed class SignalRHubEventPublisher(IHubContext<EventsHub, IEventsClient> hubContext) : IHubEventPublisher
{
    public Task PreferencesChangedAsync(PreferencesDto preferences, CancellationToken cancellationToken) =>
        hubContext.Clients.All.PreferencesChanged(preferences);

    public Task HostSettingsChangedAsync(HostSettingsDto settings, CancellationToken cancellationToken) =>
        hubContext.Clients.All.HostSettingsChanged(settings);
}
