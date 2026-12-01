using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.RemotePlay;

namespace PlayStationHub.Integrations.Chiaki;

/// <summary>Runs Chiaki-ng's <c>stream</c> command as a child process of the hub (see docs/remote-play-chiaki.md).</summary>
internal sealed class ChiakiRemotePlayClient(IProcessRunner processes, ILogger<ChiakiRemotePlayClient> logger) : IRemotePlayClient
{
    /// <summary>A leftover process started within this margin of the recorded time is the same process.</summary>
    private static readonly TimeSpan StartTimeTolerance = TimeSpan.FromSeconds(2);

    public IRemotePlayProcess Launch(RemotePlayLaunch launch, Action<string> onOutput)
    {
        ArgumentNullException.ThrowIfNull(launch);
        ArgumentNullException.ThrowIfNull(onOutput);

        var startInfo = new ProcessStartInfo(launch.Installation.FileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in Arguments(launch))
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        var exited = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        process.Exited += (_, _) => exited.TrySetResult(process.ExitCode);
        process.OutputDataReceived += (_, e) => Forward(e.Data, onOutput);
        process.ErrorDataReceived += (_, e) => Forward(e.Data, onOutput);

        try
        {
            if (!process.Start())
            {
                throw new RemotePlayLaunchException("O Chiaki-ng não pôde ser iniciado.");
            }
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            process.Dispose();
            throw new RemotePlayLaunchException($"O Chiaki-ng não pôde ser iniciado: {exception.Message}", exception);
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        logger.LogInformation("Started {FileName} (process {ProcessId}) for {IpAddress}", startInfo.FileName, process.Id, launch.IpAddress);
        return new ChiakiProcess(process, exited.Task, processes, logger);
    }

    public bool TryTerminateLeftover(int processId, DateTimeOffset processStartedAt)
    {
        Process process;
        try
        {
            process = Process.GetProcessById(processId);
        }
        catch (ArgumentException)
        {
            return false;
        }

        using (process)
        {
            try
            {
                if ((new DateTimeOffset(process.StartTime) - processStartedAt).Duration() > StartTimeTolerance)
                {
                    return false;
                }

                logger.LogWarning("Terminating Chiaki-ng process {ProcessId} left by a previous hub run", processId);
                process.Kill(entireProcessTree: true);
                return true;
            }
            catch (InvalidOperationException)
            {
                // Exited meanwhile.
                return false;
            }
        }
    }

    /// <summary>Options must precede the command: Chiaki-ng treats everything after it as positional.</summary>
    internal static List<string> Arguments(RemotePlayLaunch launch)
    {
        var arguments = new List<string>(launch.Installation.BaseArguments);
        switch (launch.WindowMode)
        {
            case RemotePlayWindowMode.Fullscreen:
                arguments.Add("--fullscreen");
                break;
            case RemotePlayWindowMode.Zoom:
                arguments.Add("--zoom");
                break;
            case RemotePlayWindowMode.Stretch:
                arguments.Add("--stretch");
                break;
        }

        arguments.AddRange(["stream", launch.Registration, launch.IpAddress]);
        return arguments;
    }

    private static void Forward(string? line, Action<string> onOutput)
    {
        if (!string.IsNullOrWhiteSpace(line))
        {
            onOutput(line);
        }
    }

    private sealed class ChiakiProcess(Process process, Task<int> exited, IProcessRunner processes, ILogger logger) : IRemotePlayProcess
    {
        public int ProcessId { get; } = process.Id;

        public DateTimeOffset StartedAt { get; } = new(process.StartTime);

        public Task<int> Exited => exited;

        public async Task StopAsync(TimeSpan grace, CancellationToken cancellationToken)
        {
            if (exited.IsCompleted)
            {
                return;
            }

            try
            {
                // SIGTERM lets Qt close the window cleanly; the whole tree is signalled because Flatpak runs Chiaki-ng
                // as a grandchild of the process the hub started.
                var tree = Descendants(ProcessId).Prepend(ProcessId).Select(id => id.ToString(CultureInfo.InvariantCulture)).ToList();
                await processes.RunAsync("kill", ["-TERM", .. tree], TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);

                if (await Task.WhenAny(exited, Task.Delay(grace, cancellationToken)).ConfigureAwait(false) == exited)
                {
                    return;
                }

                logger.LogWarning("Chiaki-ng process {ProcessId} did not close after {Grace}; killing it", ProcessId, grace);
            }
            catch (OperationCanceledException)
            {
                // Out of time (e.g. the hub is shutting down): the client must still not outlive the request.
                logger.LogWarning("Graceful stop of Chiaki-ng process {ProcessId} was cancelled; killing it", ProcessId);
            }

            Kill();
            await exited.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
        }

        public void Kill()
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // Already exited.
            }
        }

        public ValueTask DisposeAsync()
        {
            process.Dispose();
            return ValueTask.CompletedTask;
        }

        private static List<int> Descendants(int processId)
        {
            var result = new List<int>();
            var pending = new Stack<int>([processId]);
            while (pending.Count > 0)
            {
                var current = pending.Pop();
                var tasks = $"/proc/{current}/task";
                if (!Directory.Exists(tasks))
                {
                    continue;
                }

                foreach (var task in Directory.EnumerateDirectories(tasks))
                {
                    string children;
                    try
                    {
                        children = File.ReadAllText(Path.Combine(task, "children"));
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        // The task or process ended while being read.
                        continue;
                    }

                    foreach (var child in children.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (int.TryParse(child, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
                        {
                            result.Add(id);
                            pending.Push(id);
                        }
                    }
                }
            }

            return result;
        }
    }
}
