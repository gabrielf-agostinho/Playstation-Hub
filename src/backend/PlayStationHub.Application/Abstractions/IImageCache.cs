namespace PlayStationHub.Application.Abstractions;

/// <summary>
/// Keeps remote images (avatars, game covers) on disk so clients load them from the hub: the web interface only
/// allows its own origin, and other devices on the network never contact third parties.
/// </summary>
public interface IImageCache
{
    /// <summary>Downloads the image if needed and returns its local id, or null when it cannot be fetched.</summary>
    Task<string?> CacheAsync(Uri source, CancellationToken cancellationToken);

    /// <summary>Stores an image sent by the user (e.g. a game cover).</summary>
    /// <exception cref="Common.RequestValidationException">Not a supported image, or too large.</exception>
    Task<string> StoreAsync(Stream content, string contentType, CancellationToken cancellationToken);

    /// <summary>Opens a cached image, or null when the id is unknown.</summary>
    (Stream Content, string ContentType)? Open(string imageId);
}
