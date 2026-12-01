using PlayStationHub.Domain.Common;

namespace PlayStationHub.Domain.RemotePlay;

/// <summary>How the Chiaki-ng window opens; maps to its mutually exclusive screen options.</summary>
public enum RemotePlayWindowMode
{
    Window = 0,
    Fullscreen = 1,
    Zoom = 2,
    Stretch = 3,
}

public sealed class RemotePlaySettings
{
    public const int SingletonId = 1;
    public const int PathMaxLength = 1024;

    private RemotePlaySettings()
    {
    }

    public int Id { get; private set; }

    /// <summary>Executable chosen by the user (e.g. an AppImage); null means automatic detection.</summary>
    public string? CustomExecutablePath { get; private set; }

    public RemotePlayWindowMode WindowMode { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static RemotePlaySettings CreateDefault(DateTimeOffset now) => new()
    {
        Id = SingletonId,
        WindowMode = RemotePlayWindowMode.Window,
        UpdatedAt = now,
    };

    public void Update(string? customExecutablePath, RemotePlayWindowMode windowMode, DateTimeOffset now)
    {
        var path = string.IsNullOrWhiteSpace(customExecutablePath) ? null : customExecutablePath.Trim();
        if (path is not null && (path.Length > PathMaxLength || !Path.IsPathFullyQualified(path)))
        {
            throw new DomainValidationException(nameof(CustomExecutablePath), "Informe o caminho completo do executável, como /home/usuario/Aplicativos/chiaki-ng.AppImage.");
        }

        CustomExecutablePath = path;
        WindowMode = Enum.IsDefined(windowMode)
            ? windowMode
            : throw new DomainValidationException(nameof(WindowMode), "Modo de janela inválido.");
        UpdatedAt = now;
    }
}
