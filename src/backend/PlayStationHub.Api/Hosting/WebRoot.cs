using Microsoft.Extensions.FileProviders;

namespace PlayStationHub.Api.Hosting;

/// <summary>Locates the compiled Angular application served by the backend.</summary>
internal sealed class WebRoot
{
    public const string EnvironmentVariable = "PSHUB_WEB_ROOT";

    private WebRoot(string path, IFileProvider? fileProvider)
    {
        Path = path;
        FileProvider = fileProvider;
    }

    public string Path { get; }

    /// <summary>Null when the frontend has not been built, in which case only the API is served.</summary>
    public IFileProvider? FileProvider { get; }

    public static WebRoot Resolve()
    {
        var configured = Environment.GetEnvironmentVariable(EnvironmentVariable);
        var path = System.IO.Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
            ? System.IO.Path.Combine(AppContext.BaseDirectory, "wwwroot")
            : configured);

        var hasIndex = File.Exists(System.IO.Path.Combine(path, "index.html"));
        return new WebRoot(path, hasIndex ? new PhysicalFileProvider(path) : null);
    }
}
