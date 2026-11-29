using System.Net;

namespace PlayStationHub.Api.Security;

internal static class LocalRequest
{
    /// <summary>
    /// True when the request comes from this machine and addresses it by a loopback name. Checking the
    /// Host header as well blocks DNS-rebinding pages from using privileges reserved for local access.
    /// </summary>
    public static bool IsTrusted(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var remote = context.Connection.RemoteIpAddress;
        if (remote is null || !IPAddress.IsLoopback(remote))
        {
            return false;
        }

        var host = context.Request.Host.Host;
        return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(host.Trim('[', ']'), out var hostAddress) && IPAddress.IsLoopback(hostAddress));
    }
}
