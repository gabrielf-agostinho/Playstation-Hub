using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.Application.Consoles;

public sealed record ConsoleDto(
    Guid Id,
    string Name,
    string IpAddress,
    string? MacAddress,
    string? HostId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static ConsoleDto From(GameConsole console) => new(
        console.Id,
        console.Name,
        console.IpAddress,
        console.MacAddress,
        console.HostId,
        console.CreatedAt,
        console.UpdatedAt);
}

public sealed record SaveConsoleCommand(string Name, string IpAddress, string? MacAddress, string? HostId);
