namespace PlayStationHub.Application.Consoles.Discovery;

/// <summary>The local network could not be used to talk to consoles (no usable interface, socket error).</summary>
public sealed class ConsoleNetworkException : Exception
{
    public ConsoleNetworkException()
    {
    }

    public ConsoleNetworkException(string message)
        : base(message)
    {
    }

    public ConsoleNetworkException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
