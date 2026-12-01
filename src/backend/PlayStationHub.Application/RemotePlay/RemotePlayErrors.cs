namespace PlayStationHub.Application.RemotePlay;

/// <summary>Turns what Chiaki-ng printed into a message the user can act on (see docs/remote-play-chiaki.md).</summary>
public static class RemotePlayErrors
{
    private static readonly (string Fragment, string Message)[] Known =
    [
        ("No configuration found", "O Chiaki-ng não encontrou o registro deste console. Registre o console no Chiaki-ng novamente."),
        ("Must choose between fullscreen", "As opções de tela do Chiaki-ng são incompatíveis. Revise o modo de janela nas configurações."),
        ("passcode", "O código de acesso da conta PSN informado é inválido."),
        ("Invalid regist key", "As chaves de registro do console são inválidas. Registre o console no Chiaki-ng novamente."),
        ("SDL", "O Chiaki-ng não conseguiu abrir a janela ou o áudio neste computador (SDL)."),
        ("cannot open display", "O Chiaki-ng não conseguiu abrir a janela: não há sessão gráfica disponível para o hub."),
        ("could not connect to display", "O Chiaki-ng não conseguiu abrir a janela: não há sessão gráfica disponível para o hub."),
    ];

    /// <param name="output">The last lines the client wrote, oldest first.</param>
    public static string Describe(int exitCode, IReadOnlyList<string> output)
    {
        var text = string.Join('\n', output);
        foreach (var (fragment, message) in Known)
        {
            if (text.Contains(fragment, StringComparison.OrdinalIgnoreCase))
            {
                return message;
            }
        }

        var last = output.LastOrDefault(line => !string.IsNullOrWhiteSpace(line))?.Trim();
        var reason = exitCode == 0 ? "O Chiaki-ng encerrou logo após iniciar." : $"O Chiaki-ng encerrou com o código {exitCode}.";
        return last is null ? reason : $"{reason} Última mensagem: {last}";
    }
}
