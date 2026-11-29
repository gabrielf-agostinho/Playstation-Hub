namespace PlayStationHub.Application.SystemStatus;

public enum HostMode
{
    Standalone = 0,
    Desktop = 1,
}

public sealed record HostRuntimeInfo(string Version, HostMode Mode, DateTimeOffset StartedAt, string OperatingSystem);
