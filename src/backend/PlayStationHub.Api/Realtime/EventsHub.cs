using Microsoft.AspNetCore.SignalR;

namespace PlayStationHub.Api.Realtime;

internal sealed class EventsHub : Hub<IEventsClient>
{
    public const string Path = "/hubs/events";

    private readonly ConnectionRegistry _registry;
    private readonly ILogger<EventsHub> _logger;

    public EventsHub(ConnectionRegistry registry, ILogger<EventsHub> logger)
    {
        _registry = registry;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var count = _registry.Add(Context.ConnectionId);
        _logger.LogDebug("Realtime client {ConnectionId} connected ({Count} active)", Context.ConnectionId, count);
        await Clients.All.ConnectedClientsChanged(count).ConfigureAwait(false);
        await base.OnConnectedAsync().ConfigureAwait(false);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var count = _registry.Remove(Context.ConnectionId);
        _logger.LogDebug("Realtime client {ConnectionId} disconnected ({Count} active)", Context.ConnectionId, count);
        await Clients.All.ConnectedClientsChanged(count).ConfigureAwait(false);
        await base.OnDisconnectedAsync(exception).ConfigureAwait(false);
    }
}
