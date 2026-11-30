using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.IntegrationTests.Infrastructure;

/// <summary>Records wake-up requests; <see cref="OnWake"/> lets a test make the console "wake up".</summary>
public sealed class FakeConsoleWaker : IConsoleWaker
{
    private readonly List<(string IpAddress, ulong Credential)> _sent = [];

    public Action? OnWake { get; set; }

    public IReadOnlyList<(string IpAddress, ulong Credential)> Sent
    {
        get
        {
            lock (_sent)
            {
                return [.. _sent];
            }
        }
    }

    public Task SendWakeAsync(string ipAddress, ulong credential, CancellationToken cancellationToken)
    {
        lock (_sent)
        {
            _sent.Add((ipAddress, credential));
        }

        OnWake?.Invoke();
        return Task.CompletedTask;
    }
}
