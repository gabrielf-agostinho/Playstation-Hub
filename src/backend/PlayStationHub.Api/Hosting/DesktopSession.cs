using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PlayStationHub.Api.Hosting;

/// <summary>
/// Present only when the backend was launched by the desktop shell, which hands over a per-launch secret.
/// The secret lets the shell open an authenticated window and request a graceful shutdown.
/// </summary>
public sealed class DesktopSession
{
    public const string TokenEnvironmentVariable = "PSHUB_DESKTOP_TOKEN";
    public const string ParentProcessEnvironmentVariable = "PSHUB_PARENT_PID";
    public const string TokenHeader = "X-PSHub-Desktop-Token";
    private const int MinimumTokenLength = 32;

    private readonly byte[] _token;

    private DesktopSession(string token, int? parentProcessId)
    {
        _token = Encoding.UTF8.GetBytes(token);
        ParentProcessId = parentProcessId;
        InstanceId = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    }

    public int? ParentProcessId { get; }

    /// <summary>Embedded in desktop cookies so they stop working once this process exits.</summary>
    public string InstanceId { get; }

    /// <summary>Reads and then clears the variables so that processes started by the hub do not inherit them.</summary>
    public static DesktopSession? FromEnvironment()
    {
        var token = Environment.GetEnvironmentVariable(TokenEnvironmentVariable);
        var parent = Environment.GetEnvironmentVariable(ParentProcessEnvironmentVariable);
        Environment.SetEnvironmentVariable(TokenEnvironmentVariable, null);
        Environment.SetEnvironmentVariable(ParentProcessEnvironmentVariable, null);

        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        if (token.Length < MinimumTokenLength)
        {
            throw new InvalidOperationException($"{TokenEnvironmentVariable} must have at least {MinimumTokenLength} characters.");
        }

        int? parentProcessId = int.TryParse(parent, NumberStyles.None, CultureInfo.InvariantCulture, out var pid) ? pid : null;
        return new DesktopSession(token, parentProcessId);
    }

    internal static DesktopSession CreateForTesting(string token, int? parentProcessId = null) => new(token, parentProcessId);

    public bool IsValidToken(string? candidate) =>
        !string.IsNullOrEmpty(candidate)
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(candidate), _token);
}
