using PlayStationHub.Domain.RemotePlay;

namespace PlayStationHub.Application.Abstractions;

/// <param name="Registration">How the client finds the console's keys (for Chiaki-ng, the registered nickname).</param>
public sealed record RemotePlayLaunch(ChiakiInstallation Installation, string Registration, string IpAddress, RemotePlayWindowMode WindowMode);

/// <summary>A running Remote Play client.</summary>
public interface IRemotePlayProcess : IAsyncDisposable
{
    int ProcessId { get; }

    DateTimeOffset StartedAt { get; }

    /// <summary>Completes with the exit code when the client ends.</summary>
    Task<int> Exited { get; }

    /// <summary>Asks the client to close, then forces it after <paramref name="grace"/>.</summary>
    Task StopAsync(TimeSpan grace, CancellationToken cancellationToken);

    /// <summary>Ends the client and its child processes immediately.</summary>
    void Kill();
}

public sealed class RemotePlayLaunchException : Exception
{
    public RemotePlayLaunchException()
    {
    }

    public RemotePlayLaunchException(string message)
        : base(message)
    {
    }

    public RemotePlayLaunchException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Starts Remote Play sessions. Today an external client (Chiaki-ng); an integrated player could implement
/// this contract later without changing use cases, API or UI.
/// </summary>
public interface IRemotePlayClient
{
    /// <param name="onOutput">Receives each line the client writes, for logging and error reporting.</param>
    /// <exception cref="RemotePlayLaunchException">The client could not be started.</exception>
    IRemotePlayProcess Launch(RemotePlayLaunch launch, Action<string> onOutput);

    /// <summary>
    /// Ends a client left running by a previous hub process. Only acts when the process still has the same
    /// identity (id and start time), so an unrelated process that reused the id is never touched.
    /// </summary>
    bool TryTerminateLeftover(int processId, DateTimeOffset processStartedAt);
}
