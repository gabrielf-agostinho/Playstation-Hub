using System.Globalization;
using PlayStationHub.Application.Hosting;

namespace PlayStationHub.Api.Hosting;

internal static class HostEnvironmentOverrides
{
    public const string ListenAddressVariable = "PSHUB_LISTEN_ADDRESS";
    public const string PortVariable = "PSHUB_PORT";

    public static HostSettings Apply(HostSettings saved)
    {
        var address = Environment.GetEnvironmentVariable(ListenAddressVariable);
        var portValue = Environment.GetEnvironmentVariable(PortVariable);
        if (string.IsNullOrWhiteSpace(address) && string.IsNullOrWhiteSpace(portValue))
        {
            return saved;
        }

        var port = saved.Port;
        if (!string.IsNullOrWhiteSpace(portValue)
            && !int.TryParse(portValue, NumberStyles.None, CultureInfo.InvariantCulture, out port))
        {
            throw new InvalidOperationException($"{PortVariable} must be a number.");
        }

        return HostSettings.Create(string.IsNullOrWhiteSpace(address) ? saved.ListenAddress : address, port, saved.UseHttps);
    }
}
