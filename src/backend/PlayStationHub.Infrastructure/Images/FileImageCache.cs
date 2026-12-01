using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;

namespace PlayStationHub.Infrastructure.Images;

/// <summary>
/// Disk cache for remote images, addressed by a hash of their URL. Only HTTPS images from PlayStation hosts are
/// fetched, so the hub cannot be used to make requests to arbitrary addresses.
/// </summary>
internal sealed partial class FileImageCache(string directory, HttpClient http, ILogger<FileImageCache> logger) : IImageCache
{
    public const long MaxBytes = 5 * 1024 * 1024;

    private static readonly string[] AllowedHostSuffixes = [".playstation.com", ".playstation.net"];

    private static readonly Dictionary<string, string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = "jpg",
        ["image/png"] = "png",
        ["image/webp"] = "webp",
        ["image/gif"] = "gif",
    };

    public async Task<string?> CacheAsync(Uri source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!IsAllowed(source))
        {
            logger.LogWarning("Refusing to cache image from {Host}", source.Host);
            return null;
        }

        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(source.AbsoluteUri)))[..32];
        Directory.CreateDirectory(directory);
        var existing = Directory.EnumerateFiles(directory, hash + ".*").FirstOrDefault(f => !f.EndsWith(".tmp", StringComparison.Ordinal));
        if (existing is not null)
        {
            return Path.GetFileName(existing);
        }

        try
        {
            using var response = await http.GetAsync(source, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (!response.IsSuccessStatusCode || contentType is null || !Extensions.TryGetValue(contentType, out var extension)
                || response.Content.Headers.ContentLength > MaxBytes)
            {
                logger.LogDebug("Image from {Host} not cached: status {Status}, type {Type}", source.Host, (int)response.StatusCode, contentType);
                return null;
            }

            var id = $"{hash}.{extension}";
            var temporary = Path.Combine(directory, id + ".tmp");
            if (!await CopyLimitedAsync(response, temporary, cancellationToken).ConfigureAwait(false))
            {
                File.Delete(temporary);
                return null;
            }

            File.Move(temporary, Path.Combine(directory, id), overwrite: true);
            return id;
        }
        catch (HttpRequestException exception)
        {
            // A missing image is cosmetic: callers keep working without it.
            logger.LogDebug(exception, "Image from {Host} could not be downloaded", source.Host);
            return null;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    public async Task<string> StoreAsync(Stream content, string contentType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaxBytes)
            {
                throw new RequestValidationException("File", $"A imagem deve ter no máximo {MaxBytes / (1024 * 1024)} MB.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        // The declared type comes from the client; the bytes decide what the file really is.
        var bytes = buffer.ToArray();
        var extension = Sniff(bytes) ?? throw new RequestValidationException("File", "Envie uma imagem PNG, JPEG, WebP ou GIF.");
        var id = $"{Convert.ToHexStringLower(SHA256.HashData(bytes))[..32]}.{extension}";
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, id);
        if (!File.Exists(path))
        {
            var temporary = path + ".tmp";
            await File.WriteAllBytesAsync(temporary, bytes, cancellationToken).ConfigureAwait(false);
            File.Move(temporary, path, overwrite: true);
        }

        logger.LogDebug("Stored uploaded image {ImageId} (declared {ContentType})", id, contentType);
        return id;
    }

    internal static string? Sniff(ReadOnlySpan<byte> bytes) => bytes switch
    {
        [0x89, 0x50, 0x4E, 0x47, ..] => "png",
        [0xFF, 0xD8, 0xFF, ..] => "jpg",
        [0x47, 0x49, 0x46, 0x38, ..] => "gif",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "webp",
        _ => null,
    };

    public (Stream Content, string ContentType)? Open(string imageId)
    {
        var match = IdPattern().Match(imageId ?? string.Empty);
        if (!match.Success)
        {
            return null;
        }

        var path = Path.Combine(directory, imageId!);
        if (!File.Exists(path))
        {
            return null;
        }

        var contentType = Extensions.First(pair => pair.Value == match.Groups[1].Value).Key;
        return (File.OpenRead(path), contentType);
    }

    internal static bool IsAllowed(Uri source) =>
        source.Scheme == Uri.UriSchemeHttps
        && AllowedHostSuffixes.Any(suffix => source.Host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

    /// <summary>Copies the body, giving up when it exceeds <see cref="MaxBytes"/> (the length header may be absent or wrong).</summary>
    private static async Task<bool> CopyLimitedAsync(HttpResponseMessage response, string destination, CancellationToken cancellationToken)
    {
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var output = File.Create(destination);
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > MaxBytes)
            {
                return false;
            }

            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    [GeneratedRegex("^[0-9a-f]{32}\\.(jpg|png|webp|gif)$")]
    private static partial Regex IdPattern();
}
