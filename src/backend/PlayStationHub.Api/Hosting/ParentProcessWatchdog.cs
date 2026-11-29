using System.Diagnostics;

namespace PlayStationHub.Api.Hosting;

/// <summary>
/// Stops the backend when the desktop shell that launched it disappears (crash or forced kill),
/// so the backend never lingers as an orphan process.
/// </summary>
internal sealed class ParentProcessWatchdog(
    DesktopSession desktopSession,
    IHostApplicationLifetime lifetime,
    ILogger<ParentProcessWatchdog> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (desktopSession.ParentProcessId is not { } parentId)
        {
            return;
        }

        using var parent = TryGetProcess(parentId);
        if (parent is null)
        {
            logger.LogWarning("Desktop shell process {ParentProcessId} is not running; stopping backend", parentId);
            lifetime.StopApplication();
            return;
        }

        logger.LogInformation("Watching desktop shell process {ParentProcessId}", parentId);
        using var timer = new PeriodicTimer(PollInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            parent.Refresh();
            if (parent.HasExited)
            {
                logger.LogWarning("Desktop shell process {ParentProcessId} exited; stopping backend", parentId);
                lifetime.StopApplication();
                return;
            }
        }
    }

    private static Process? TryGetProcess(int processId)
    {
        try
        {
            return Process.GetProcessById(processId);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
