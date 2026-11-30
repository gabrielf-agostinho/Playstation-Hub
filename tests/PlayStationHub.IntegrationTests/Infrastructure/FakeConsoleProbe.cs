using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.IntegrationTests.Infrastructure;

/// <summary>Answers checks with a scripted result; by default nothing answers and ping is unavailable.</summary>
public sealed class FakeConsoleProbe(ProbeResult? result = null) : IConsoleProbe
{
    public ProbeResult Result { get; set; } = result ?? new ProbeResult(null, null, null);

    public Task<ProbeResult> ProbeAsync(string ipAddress, CancellationToken cancellationToken) => Task.FromResult(Result);
}
