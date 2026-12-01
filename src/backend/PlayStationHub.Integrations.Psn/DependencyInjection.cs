using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Integrations.Psn;

public static class DependencyInjection
{
    public static IServiceCollection AddPsnIntegration(this IServiceCollection services)
    {
        services.AddSingleton<PsnRateLimiter>();
        services.AddSingleton<IPsnClient>(provider =>
        {
            // Redirects are not followed: the NPSSO exchange reads the code from the redirect itself.
            var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, PooledConnectionLifetime = TimeSpan.FromMinutes(10) };
            var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("PlayStationHub/0.1");
            return new PsnClient(http, provider.GetRequiredService<PsnRateLimiter>(), provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<ILogger<PsnClient>>());
        });
        return services;
    }
}
