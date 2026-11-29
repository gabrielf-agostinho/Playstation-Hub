using PlayStationHub.Application.Hosting;
using PlayStationHub.Infrastructure.Hosting;

namespace PlayStationHub.UnitTests.Infrastructure;

public sealed class JsonHostSettingsStoreTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("pshub-host-").FullName;

    private string FilePath => Path.Combine(_directory, "config", "hub.json");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Missing_file_yields_loopback_defaults()
    {
        Assert.Equal(HostSettings.Default, new JsonHostSettingsStore(FilePath).Load());
    }

    [Fact]
    public async Task Saved_settings_round_trip()
    {
        var store = new JsonHostSettingsStore(FilePath);
        var settings = HostSettings.Create("0.0.0.0", 6000, useHttps: true);

        await store.SaveAsync(settings, TestContext.Current.CancellationToken);

        Assert.Equal(settings, new JsonHostSettingsStore(FilePath).Load());
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Partial_file_falls_back_to_defaults_for_missing_values()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """{ "port": 7000 }""");

        Assert.Equal(new HostSettings("127.0.0.1", 7000, false), new JsonHostSettingsStore(FilePath).Load());
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "port": 80 }""")]
    [InlineData("""{ "listenAddress": "everywhere" }""")]
    public void Invalid_file_fails_with_actionable_message(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);

        var exception = Assert.Throws<InvalidOperationException>(() => new JsonHostSettingsStore(FilePath).Load());
        Assert.Contains(FilePath, exception.Message, StringComparison.Ordinal);
    }
}
