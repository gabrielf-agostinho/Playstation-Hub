using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.RemotePlay;

namespace PlayStationHub.Application.RemotePlay;

public sealed class RemotePlayBusyException : Exception
{
    public RemotePlayBusyException()
        : base("Já existe uma sessão de Remote Play em andamento. Encerre-a antes de iniciar outra.")
    {
    }

    public RemotePlayBusyException(string message)
        : base(message)
    {
    }

    public RemotePlayBusyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Owns the (single) Remote Play session of the hub: starts the client, follows it until it exits, records the
/// outcome and makes sure no client is left running when the hub stops. Registered as a singleton.
/// </summary>
public sealed class RemotePlaySessionManager(
    IServiceScopeFactory scopes,
    IRemotePlayClient client,
    IHubEventPublisher eventPublisher,
    IDomainEventPublisher domainEvents,
    TimeProvider timeProvider,
    ILogger<RemotePlaySessionManager> logger) : IDisposable
{
    /// <summary>A client still running after this long counts as an active session rather than a failed start.</summary>
    public static readonly TimeSpan ActiveAfter = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan StopGrace = TimeSpan.FromSeconds(5);

    private const int OutputLines = 40;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private Running? _current;

    public void Dispose() => _gate.Dispose();

    /// <summary>The open session, if any.</summary>
    public RemotePlaySessionDto? Current => _current?.Snapshot;

    public async Task<RemotePlaySessionDto> StartAsync(Guid consoleId, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_current is not null)
            {
                throw new RemotePlayBusyException();
            }

            await using var scope = scopes.CreateAsyncScope();
            var (launch, console) = await scope.ServiceProvider.GetRequiredService<RemotePlayReadinessService>().PrepareAsync(consoleId, cancellationToken).ConfigureAwait(false);

            var output = new Queue<string>();
            var process = client.Launch(launch, line => Capture(output, line));
            var clientName = launch.Installation.Kind switch
            {
                ChiakiInstallationKind.Flatpak => "Chiaki-ng (Flatpak)",
                ChiakiInstallationKind.AppImage => "Chiaki-ng (AppImage)",
                _ => "Chiaki-ng (nativo)",
            };
            var session = RemotePlaySession.Start(console.Id, clientName, process.ProcessId, process.StartedAt, timeProvider.GetUtcNow());

            var repository = scope.ServiceProvider.GetRequiredService<IRemotePlaySessionRepository>();
            repository.Add(session);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            var running = new Running(session, console.Name, process, output);
            _current = running;
            logger.LogInformation("Remote Play session {SessionId} started for console {ConsoleId} with process {ProcessId}", session.Id, console.Id, process.ProcessId);

            await eventPublisher.RemotePlaySessionChangedAsync(running.Snapshot, cancellationToken).ConfigureAwait(false);
            await domainEvents.PublishAsync(new RemotePlaySessionStarted(session.Id, console.Id, session.StartedAt), cancellationToken).ConfigureAwait(false);

            running.Monitor = Task.Run(() => MonitorAsync(running), CancellationToken.None);
            return running.Snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Returns false when <paramref name="sessionId"/> is not the open session.</summary>
    public async Task<bool> StopAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var running = _current;
        if (running is null || running.Session.Id != sessionId)
        {
            return false;
        }

        running.StoppedByUser = true;
        logger.LogInformation("Stopping Remote Play session {SessionId} at the user's request", sessionId);
        await running.Process.StopAsync(StopGrace, cancellationToken).ConfigureAwait(false);
        await running.Monitor.ConfigureAwait(false);
        return true;
    }

    /// <summary>Called when the hub stops: the client must not outlive it, whatever happens to the shutdown token.</summary>
    public async Task ShutdownAsync(CancellationToken cancellationToken)
    {
        if (_current is not { } running)
        {
            return;
        }

        logger.LogInformation("Hub stopping; ending Remote Play session {SessionId}", running.Session.Id);
        running.StoppedByUser = true;
        try
        {
            await running.Process.StopAsync(StopGrace, cancellationToken).ConfigureAwait(false);
            await running.Monitor.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is OperationCanceledException or TimeoutException)
        {
            logger.LogWarning("Remote Play session {SessionId} could not be closed gracefully during shutdown; killing the client", running.Session.Id);
            running.Process.Kill();
        }
    }

    /// <summary>Called at startup: closes sessions a crashed hub left open and ends their clients if still running.</summary>
    public async Task RecoverAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRemotePlaySessionRepository>();
        var open = await repository.ListOpenAsync(cancellationToken).ConfigureAwait(false);
        foreach (var session in open)
        {
            var terminated = session.ProcessId is { } pid && session.ProcessStartedAt is { } started && client.TryTerminateLeftover(pid, started);
            session.Finish(
                RemotePlaySessionState.Interrupted,
                null,
                terminated
                    ? "O hub foi encerrado inesperadamente durante a sessão; o Chiaki-ng que continuava aberto foi fechado."
                    : "O hub foi encerrado inesperadamente durante a sessão; o horário real de término é desconhecido.",
                timeProvider.GetUtcNow());
            logger.LogWarning("Remote Play session {SessionId} was left open by a previous run (client terminated: {Terminated})", session.Id, terminated);
        }

        if (open.Count > 0)
        {
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task MonitorAsync(Running running)
    {
        try
        {
            await FollowAsync(running).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Last boundary of a background task: without it the hub would consider the session open forever.
            logger.LogError(exception, "Following Remote Play session {SessionId} failed", running.Session.Id);
        }
        finally
        {
            if (ReferenceEquals(_current, running))
            {
                _current = null;
            }
        }
    }

    private async Task FollowAsync(Running running)
    {
        var exited = running.Process.Exited;
        if (await Task.WhenAny(exited, Task.Delay(ActiveAfter, timeProvider)).ConfigureAwait(false) != exited)
        {
            await UpdateAsync(running, session => session.MarkActive()).ConfigureAwait(false);
            logger.LogInformation("Remote Play session {SessionId} is active", running.Session.Id);
        }

        var exitCode = await exited.ConfigureAwait(false);
        var output = running.OutputSnapshot();
        var livedLongEnough = running.Session.State == RemotePlaySessionState.Active;

        // Chiaki-ng exits with 0 even when a session fails mid-way; only error exits and immediate quits are failures.
        var failed = !running.StoppedByUser && (exitCode != 0 || !livedLongEnough);
        var error = failed ? RemotePlayErrors.Describe(exitCode, output) : null;

        await UpdateAsync(running, session =>
        {
            if (running.StoppedByUser)
            {
                session.MarkStoppedByUser();
            }

            session.Finish(failed ? RemotePlaySessionState.Failed : RemotePlaySessionState.Ended, exitCode, error, timeProvider.GetUtcNow());
        }).ConfigureAwait(false);

        if (failed)
        {
            logger.LogWarning("Remote Play session {SessionId} failed with exit code {ExitCode}: {Error}", running.Session.Id, exitCode, error);
        }
        else
        {
            logger.LogInformation("Remote Play session {SessionId} ended after {Duration}", running.Session.Id, running.Session.Duration);
        }

        await running.Process.DisposeAsync().ConfigureAwait(false);
        _current = null;

        await eventPublisher.RemotePlaySessionChangedAsync(running.Snapshot, CancellationToken.None).ConfigureAwait(false);
        await domainEvents.PublishAsync(
            new RemotePlaySessionEnded(running.Session.Id, running.Session.ConsoleId, running.Session.State, running.Session.Duration ?? TimeSpan.Zero, timeProvider.GetUtcNow()),
            CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Applies a change to the persisted session and to the in-memory copy, then broadcasts it.</summary>
    private async Task UpdateAsync(Running running, Action<RemotePlaySession> change)
    {
        await using var scope = scopes.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<IRemotePlaySessionRepository>().FindAsync(running.Session.Id, CancellationToken.None).ConfigureAwait(false);
        if (stored is not null)
        {
            change(stored);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        }

        change(running.Session);
        await eventPublisher.RemotePlaySessionChangedAsync(running.Snapshot, CancellationToken.None).ConfigureAwait(false);
    }

    private void Capture(Queue<string> output, string line)
    {
        // Client output is diagnostic text; it goes to the hub's logs and feeds error messages.
        logger.LogInformation("Chiaki-ng: {Line}", line);
        lock (output)
        {
            output.Enqueue(line);
            while (output.Count > OutputLines)
            {
                output.Dequeue();
            }
        }
    }

    private sealed class Running(RemotePlaySession session, string consoleName, IRemotePlayProcess process, Queue<string> output)
    {
        public RemotePlaySession Session { get; } = session;

        public IRemotePlayProcess Process { get; } = process;

        public Task Monitor { get; set; } = Task.CompletedTask;

        private volatile bool _stoppedByUser;

        public bool StoppedByUser
        {
            get => _stoppedByUser;
            set => _stoppedByUser = value;
        }

        public RemotePlaySessionDto Snapshot => RemotePlaySessionDto.From(Session, consoleName);

        public IReadOnlyList<string> OutputSnapshot()
        {
            lock (output)
            {
                return [.. output];
            }
        }
    }
}
