using PlayStationHub.Domain.Common;

namespace PlayStationHub.Domain.Games;

/// <summary>Where a piece of play history comes from; shown with every entry.</summary>
public enum PlaySource
{
    /// <summary>Play time the PSN added between two synchronizations (no start time is known).</summary>
    Psn = 0,

    /// <summary>The console reported the title as running during connectivity checks.</summary>
    Console = 1,

    /// <summary>Observed on the console while a Remote Play session of the hub was running.</summary>
    RemotePlay = 2,

    /// <summary>Entered by the user.</summary>
    Manual = 3,
}

/// <summary>One entry of a game's play history.</summary>
public sealed class PlaySession
{
    public const int NameMaxLength = 120;
    public static readonly TimeSpan MaxManualDuration = TimeSpan.FromHours(24);

    private PlaySession()
    {
        TitleName = string.Empty;
    }

    public Guid Id { get; private set; }

    /// <summary>The library entry, when the title is in the library.</summary>
    public Guid? GameId { get; private set; }

    /// <summary>Kept so entries recorded before the game entered the library still match it later.</summary>
    public string? TitleId { get; private set; }

    public string TitleName { get; private set; }

    public Guid? ConsoleId { get; private set; }

    public PlaySource Source { get; private set; }

    /// <summary>Null for PSN entries, which only know when the title was last played.</summary>
    public DateTimeOffset? StartedAt { get; private set; }

    /// <summary>For observed sessions, the last time the title was seen running; null while still open.</summary>
    public DateTimeOffset? EndedAt { get; private set; }

    public TimeSpan? Duration { get; private set; }

    public bool IsOpen => Source is PlaySource.Console or PlaySource.RemotePlay && EndedAt is null;

    /// <summary>Last observation of an open session; it ends there, not when the hub notices.</summary>
    public DateTimeOffset? LastSeenAt { get; private set; }

    public static PlaySession FromPsn(Guid gameId, string? titleId, string titleName, TimeSpan added, DateTimeOffset? lastPlayedAt, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        GameId = gameId,
        TitleId = titleId,
        TitleName = Clip(titleName),
        Source = PlaySource.Psn,
        EndedAt = lastPlayedAt ?? now,
        Duration = added,
    };

    public static PlaySession Observed(Guid consoleId, Guid? gameId, string titleId, string titleName, bool remotePlay, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        ConsoleId = consoleId,
        GameId = gameId,
        TitleId = titleId,
        TitleName = Clip(titleName),
        Source = remotePlay ? PlaySource.RemotePlay : PlaySource.Console,
        StartedAt = now,
        LastSeenAt = now,
    };

    public static PlaySession Manual(Guid gameId, string titleName, DateTimeOffset startedAt, TimeSpan duration, DateTimeOffset now)
    {
        if (duration <= TimeSpan.Zero || duration > MaxManualDuration)
        {
            throw new DomainValidationException(nameof(Duration), "A duração deve ser maior que zero e de no máximo 24 horas.");
        }

        if (startedAt > now)
        {
            throw new DomainValidationException(nameof(StartedAt), "A sessão não pode começar no futuro.");
        }

        return new PlaySession
        {
            Id = Guid.CreateVersion7(now),
            GameId = gameId,
            TitleName = Clip(titleName),
            Source = PlaySource.Manual,
            StartedAt = startedAt,
            EndedAt = startedAt + duration,
            Duration = duration,
        };
    }

    public void StillRunning(DateTimeOffset now) => LastSeenAt = now;

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        EndedAt = LastSeenAt ?? StartedAt;
        Duration = EndedAt - StartedAt;
    }

    public void LinkTo(Guid gameId) => GameId ??= gameId;

    private static string Clip(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        return trimmed.Length > NameMaxLength ? trimmed[..NameMaxLength] : trimmed;
    }
}
