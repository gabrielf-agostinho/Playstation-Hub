namespace PlayStationHub.Application.Abstractions;

public interface IConsoleWaker
{
    /// <summary>Sends one wake-up request. The console never answers it; the result is observed by checking its state.</summary>
    /// <exception cref="Consoles.Discovery.ConsoleNetworkException">The request could not be sent.</exception>
    Task SendWakeAsync(string ipAddress, ulong credential, CancellationToken cancellationToken);
}
