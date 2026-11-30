using PlayStationHub.Application.Consoles.Discovery;

namespace PlayStationHub.Application.Abstractions;

public interface IConsoleDiscoveryClient
{
    /// <summary>
    /// Searches the local network for <paramref name="duration"/>, invoking <paramref name="onFound"/> once per console.
    /// </summary>
    /// <exception cref="ConsoleNetworkException">The network could not be used at all.</exception>
    Task DiscoverAsync(TimeSpan duration, Func<DiscoveredConsole, Task> onFound, CancellationToken cancellationToken);
}
