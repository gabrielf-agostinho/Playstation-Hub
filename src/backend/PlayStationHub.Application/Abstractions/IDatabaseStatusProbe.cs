namespace PlayStationHub.Application.Abstractions;

public interface IDatabaseStatusProbe
{
    Task<bool> CanConnectAsync(CancellationToken cancellationToken);
}
