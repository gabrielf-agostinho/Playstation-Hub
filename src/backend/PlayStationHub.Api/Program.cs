using PlayStationHub.Api;
using PlayStationHub.Api.Hosting;
using PlayStationHub.Infrastructure.Paths;

try
{
    var app = await HubApplication.BuildAsync(args, HubPaths.ResolveForCurrentProcess(), DesktopSession.FromEnvironment());
    await app.RunAsync();
    return 0;
}
catch (Exception exception)
{
    // Last-resort reporting: the desktop shell shows this line to the user when startup fails.
    await Console.Error.WriteLineAsync($"PSHUB_ERROR {exception.Message}");
    Serilog.Log.Fatal(exception, "PlayStation Hub backend terminated unexpectedly");
    return 1;
}
finally
{
    await Serilog.Log.CloseAndFlushAsync();
}
