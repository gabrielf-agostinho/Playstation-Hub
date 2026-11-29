using System.Text.Json;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Application.Hosting;

namespace PlayStationHub.Infrastructure.Hosting;

public sealed class JsonHostSettingsStore(string filePath) : IHostSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public HostSettings Load()
    {
        if (!File.Exists(filePath))
        {
            return HostSettings.Default;
        }

        try
        {
            var document = JsonSerializer.Deserialize<HostSettingsDocument>(File.ReadAllText(filePath), SerializerOptions)
                ?? throw new JsonException("The file is empty.");
            return HostSettings.Create(
                document.ListenAddress ?? HostSettings.DefaultListenAddress,
                document.Port ?? HostSettings.DefaultPort,
                document.UseHttps ?? false);
        }
        catch (Exception exception) when (exception is JsonException or RequestValidationException)
        {
            throw new InvalidOperationException(
                $"O arquivo de configuração '{filePath}' é inválido: {exception.Message} Corrija-o ou remova-o para restaurar os valores padrão.",
                exception);
        }
    }

    public async Task SaveAsync(HostSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        var temporaryPath = filePath + ".tmp";
        var document = new HostSettingsDocument(settings.ListenAddress, settings.Port, settings.UseHttps);

        await using (var stream = File.Create(temporaryPath))
        {
            await JsonSerializer.SerializeAsync(stream, document, SerializerOptions, cancellationToken).ConfigureAwait(false);
        }

        File.Move(temporaryPath, filePath, overwrite: true);
    }

    private sealed record HostSettingsDocument(string? ListenAddress, int? Port, bool? UseHttps);
}
