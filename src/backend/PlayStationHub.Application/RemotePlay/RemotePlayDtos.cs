using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.RemotePlay;

namespace PlayStationHub.Application.RemotePlay;

public enum RemotePlayProblem
{
    ClientNotInstalled = 0,
    NoGraphicalSession = 1,
    ClientConfigUnreadable = 2,
    ConsoleIdentityMissing = 3,
    NotRegisteredInClient = 4,
}

public sealed record ReadinessProblemDto(RemotePlayProblem Code, string Message);

/// <param name="ClientRegistration">The console's registration name in Chiaki-ng, when found.</param>
public sealed record ConsoleReadinessDto(
    Guid ConsoleId,
    string ConsoleName,
    string IpAddress,
    string? ClientRegistration,
    IReadOnlyList<ReadinessProblemDto> Problems)
{
    public bool Ready => Problems.Count == 0;
}

public sealed record ChiakiInstallationDto(ChiakiInstallationKind Kind, string Location, string? Version, bool IsCustom)
{
    public static ChiakiInstallationDto From(ChiakiInstallation installation) =>
        new(installation.Kind, installation.Location, installation.Version, installation.IsCustom);
}

public sealed record RemotePlayStatusDto(
    ChiakiInstallationDto? Installation,
    bool GraphicalSession,
    string? ClientConfigLocation,
    RemotePlaySettingsDto Settings,
    IReadOnlyList<ConsoleReadinessDto> Consoles,
    RemotePlaySessionDto? CurrentSession);

public sealed record RemotePlaySessionDto(
    Guid Id,
    Guid ConsoleId,
    string ConsoleName,
    RemotePlaySessionState State,
    string Client,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    double? DurationSeconds,
    int? ExitCode,
    string? Error,
    bool StoppedByUser)
{
    public static RemotePlaySessionDto From(RemotePlaySession session, string consoleName) => new(
        session.Id,
        session.ConsoleId,
        consoleName,
        session.State,
        session.Client,
        session.StartedAt,
        session.EndedAt,
        session.Duration?.TotalSeconds,
        session.ExitCode,
        session.Error,
        session.StoppedByUser);
}

public sealed record RemotePlaySessionPage(IReadOnlyList<RemotePlaySessionDto> Items, int Page, int PageSize, int Total);
