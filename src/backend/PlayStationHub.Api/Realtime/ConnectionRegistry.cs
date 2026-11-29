using System.Collections.Concurrent;

namespace PlayStationHub.Api.Realtime;

internal sealed class ConnectionRegistry
{
    private readonly ConcurrentDictionary<string, byte> _connections = new();

    public int Count => _connections.Count;

    public int Add(string connectionId)
    {
        _connections.TryAdd(connectionId, 0);
        return _connections.Count;
    }

    public int Remove(string connectionId)
    {
        _connections.TryRemove(connectionId, out _);
        return _connections.Count;
    }
}
