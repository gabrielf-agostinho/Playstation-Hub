using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.Application.RemotePlay;

/// <summary>Decides whether a session can start for each console, and explains what is missing when it cannot.</summary>
public sealed class RemotePlayReadinessService(
    IGameConsoleRepository consoles,
    IChiakiInstallationDetector detector,
    IChiakiConfigSource chiakiConfig,
    RemotePlaySettingsService settings)
{
    public async Task<(ChiakiInstallation? Installation, bool GraphicalSession, string? ConfigLocation, IReadOnlyList<ConsoleReadinessDto> Consoles)> EvaluateAsync(CancellationToken cancellationToken)
    {
        var current = await settings.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
        var installation = await detector.FindAsync(current.CustomExecutablePath, cancellationToken).ConfigureAwait(false);
        var graphical = detector.HasGraphicalSession();

        ChiakiConfig? config = null;
        string? configError = null;
        try
        {
            config = await chiakiConfig.ReadLocalAsync(cancellationToken, installation?.Kind).ConfigureAwait(false);
        }
        catch (ChiakiConfigFormatException exception)
        {
            configError = exception.Message;
        }

        var registered = await consoles.ListAsync(cancellationToken).ConfigureAwait(false);
        var readiness = registered.Select(console => Evaluate(console, installation, current.CustomExecutablePath, graphical, config, configError)).ToList();
        return (installation, graphical, config?.Location, readiness);
    }

    /// <summary>Everything needed to launch, or a validation error listing what is missing.</summary>
    public async Task<(RemotePlayLaunch Launch, GameConsole Console)> PrepareAsync(Guid consoleId, CancellationToken cancellationToken)
    {
        var (installation, _, _, all) = await EvaluateAsync(cancellationToken).ConfigureAwait(false);
        var readiness = all.FirstOrDefault(c => c.ConsoleId == consoleId)
            ?? throw new RemotePlayConsoleNotFoundException();

        if (!readiness.Ready || installation is null || readiness.ClientRegistration is null)
        {
            throw new RequestValidationException("Console", string.Join(' ', readiness.Problems.Select(p => p.Message)));
        }

        var console = (await consoles.FindAsync(consoleId, cancellationToken).ConfigureAwait(false))!;
        var windowMode = (await settings.GetCurrentAsync(cancellationToken).ConfigureAwait(false)).WindowMode;
        return (new RemotePlayLaunch(installation, readiness.ClientRegistration, console.IpAddress, windowMode), console);
    }

    private static ConsoleReadinessDto Evaluate(
        GameConsole console,
        ChiakiInstallation? installation,
        string? customPath,
        bool graphical,
        ChiakiConfig? config,
        string? configError)
    {
        var problems = new List<ReadinessProblemDto>();
        if (installation is null)
        {
            problems.Add(new(RemotePlayProblem.ClientNotInstalled, customPath is null
                ? "O Chiaki-ng não foi encontrado neste computador. Instale-o ou informe o executável nas configurações."
                : "O executável do Chiaki-ng configurado não pode ser usado. Revise o caminho nas configurações."));
        }

        if (!graphical)
        {
            problems.Add(new(RemotePlayProblem.NoGraphicalSession, "O hub não está rodando numa sessão gráfica, então não consegue abrir a janela do Chiaki-ng. Inicie o hub pelo aplicativo desktop ou numa sessão com tela."));
        }

        string? registration = null;
        if (configError is not null)
        {
            problems.Add(new(RemotePlayProblem.ClientConfigUnreadable, configError));
        }
        else if (console.HostId is null && console.MacAddress is null)
        {
            problems.Add(new(RemotePlayProblem.ConsoleIdentityMissing, "Informe o identificador ou o MAC do console (a descoberta na rede preenche o identificador) para associá-lo ao registro do Chiaki-ng."));
        }
        else
        {
            registration = config?.Hosts.FirstOrDefault(h => h.IsPs5 && Matches(console, h))?.Nickname;
            if (registration is null)
            {
                problems.Add(new(RemotePlayProblem.NotRegisteredInClient, "Este console não está registrado no Chiaki-ng. Abra o Chiaki-ng, escolha o console e informe o ID da conta PSN e o PIN exibido no PS5."));
            }
        }

        return new ConsoleReadinessDto(console.Id, console.Name, console.IpAddress, registration, problems);
    }

    private static bool Matches(GameConsole console, ChiakiRegisteredHost host) =>
        host.MacAddress is not null
        && (console.HostId == host.MacAddress.Replace(":", string.Empty, StringComparison.Ordinal) || console.MacAddress == host.MacAddress);
}

public sealed class RemotePlayConsoleNotFoundException : Exception
{
    public RemotePlayConsoleNotFoundException()
        : base("Console não encontrado.")
    {
    }

    public RemotePlayConsoleNotFoundException(string message)
        : base(message)
    {
    }

    public RemotePlayConsoleNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
