using PlayStationHub.Domain.Common;

namespace PlayStationHub.Domain.Preferences;

public sealed class UserPreferences
{
    public const int SingletonId = 1;
    public const int HubNameMaxLength = 40;
    public const string DefaultHubName = "PlayStation Hub";

    private UserPreferences()
    {
        HubName = DefaultHubName;
    }

    public int Id { get; private set; }

    public string HubName { get; private set; }

    public AccentColor AccentColor { get; private set; }

    public bool ReduceMotion { get; private set; }

    public bool SidebarCollapsed { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static UserPreferences CreateDefault(DateTimeOffset now) => new()
    {
        Id = SingletonId,
        HubName = DefaultHubName,
        AccentColor = AccentColor.Blue,
        UpdatedAt = now,
    };

    public void Update(string hubName, AccentColor accentColor, bool reduceMotion, bool sidebarCollapsed, DateTimeOffset now)
    {
        HubName = NormalizeHubName(hubName);
        AccentColor = Enum.IsDefined(accentColor)
            ? accentColor
            : throw new DomainValidationException(nameof(AccentColor), "Cor de destaque inválida.");
        ReduceMotion = reduceMotion;
        SidebarCollapsed = sidebarCollapsed;
        UpdatedAt = now;
    }

    private static string NormalizeHubName(string hubName)
    {
        var trimmed = hubName?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainValidationException(nameof(HubName), "O nome do hub é obrigatório.");
        }

        if (trimmed.Length > HubNameMaxLength)
        {
            throw new DomainValidationException(nameof(HubName), $"O nome do hub deve ter no máximo {HubNameMaxLength} caracteres.");
        }

        return trimmed;
    }
}
