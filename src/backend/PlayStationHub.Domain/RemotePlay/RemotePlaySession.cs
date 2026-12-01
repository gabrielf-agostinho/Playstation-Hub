using PlayStationHub.Domain.Common;

namespace PlayStationHub.Domain.RemotePlay;

public enum RemotePlaySessionState
{
    /// <summary>The client process was started and has not yet stayed up long enough to count as active.</summary>
    Starting = 0,

    /// <summary>The client process is running.</summary>
    Active = 1,

    /// <summary>The session ended normally or was stopped.</summary>
    Ended = 2,

    /// <summary>The client failed (error exit, or quit right after starting).</summary>
    Failed = 3,

    /// <summary>The hub stopped unexpectedly while the session was running; the real end is unknown.</summary>
    Interrupted = 4,
}

public sealed class RemotePlaySession
{
    public const int ErrorMaxLength = 500;
    public const int ClientMaxLength = 32;

    private RemotePlaySession()
    {
        Client = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid ConsoleId { get; private set; }

    public RemotePlaySessionState State { get; private set; }

    /// <summary>Which client ran the session (e.g. "Chiaki-ng (Flatpak)").</summary>
    public string Client { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public int? ExitCode { get; private set; }

    public string? Error { get; private set; }

    public bool StoppedByUser { get; private set; }

    /// <summary>Identifies the client process so a session left behind by a crashed hub can be cleaned up safely.</summary>
    public int? ProcessId { get; private set; }

    public DateTimeOffset? ProcessStartedAt { get; private set; }

    public bool IsOpen => State is RemotePlaySessionState.Starting or RemotePlaySessionState.Active;

    public TimeSpan? Duration => EndedAt - StartedAt;

    public static RemotePlaySession Start(Guid consoleId, string client, int processId, DateTimeOffset processStartedAt, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        ConsoleId = consoleId,
        Client = client.Length > ClientMaxLength ? client[..ClientMaxLength] : client,
        State = RemotePlaySessionState.Starting,
        StartedAt = now,
        ProcessId = processId,
        ProcessStartedAt = processStartedAt,
    };

    public void MarkActive()
    {
        if (State == RemotePlaySessionState.Starting)
        {
            State = RemotePlaySessionState.Active;
        }
    }

    public void MarkStoppedByUser() => StoppedByUser = true;

    public void Finish(RemotePlaySessionState outcome, int? exitCode, string? error, DateTimeOffset now)
    {
        if (outcome is not (RemotePlaySessionState.Ended or RemotePlaySessionState.Failed or RemotePlaySessionState.Interrupted))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Not a final state.");
        }

        if (!IsOpen)
        {
            throw new DomainValidationException(nameof(State), "A sessão já foi encerrada.");
        }

        State = outcome;
        ExitCode = exitCode;
        Error = error is { Length: > ErrorMaxLength } ? error[..ErrorMaxLength] : error;
        EndedAt = now;
    }
}

public sealed record RemotePlaySessionStarted(Guid SessionId, Guid ConsoleId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record RemotePlaySessionEnded(
    Guid SessionId,
    Guid ConsoleId,
    RemotePlaySessionState Outcome,
    TimeSpan Duration,
    DateTimeOffset OccurredAt) : IDomainEvent;
