using Microsoft.Extensions.Logging.Abstractions;
using PlayStationHub.Infrastructure.Images;

namespace PlayStationHub.UnitTests.Infrastructure;

public sealed class FileImageCacheTests
{
    [Theory]
    [InlineData("https://image.api.playstation.com/cover.png", true)]
    [InlineData("https://psn-rsc.prod.dl.playstation.net/avatar.png", true)]
    [InlineData("http://image.api.playstation.com/cover.png", false)]
    [InlineData("https://evil.example.com/playstation.com.png", false)]
    [InlineData("https://playstation.com.evil.example/x.png", false)]
    [InlineData("https://127.0.0.1/x.png", false)]
    public void Only_https_images_from_playstation_hosts_are_fetched(string url, bool allowed) =>
        Assert.Equal(allowed, FileImageCache.IsAllowed(new Uri(url)));

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("0123456789abcdef0123456789abcdef.exe")]
    [InlineData("0123456789abcdef0123456789abcdef.png/../x")]
    [InlineData("")]
    public void Unknown_or_malformed_ids_are_not_served(string id)
    {
        using var http = new HttpClient();
        var cache = new FileImageCache(Path.GetTempPath(), http, NullLogger<FileImageCache>.Instance);

        Assert.Null(cache.Open(id));
    }
}
