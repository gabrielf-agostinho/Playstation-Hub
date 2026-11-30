using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;

namespace PlayStationHub.IntegrationTests.Infrastructure;

public sealed class HubClient : IDisposable
{
    public const string RemoteAddressHeader = "X-Test-Remote-Address";

    private readonly TestServer _server;
    private readonly IPAddress _remoteAddress;
    private readonly CookieContainer _cookies = new();

    internal HubClient(TestServer server, IPAddress remoteAddress)
    {
        _server = server;
        _remoteAddress = remoteAddress;
        Http = new HttpClient(CreateHandler()) { BaseAddress = server.BaseAddress };
    }

    public HttpClient Http { get; }

    public bool HasSessionCookie => _cookies.GetCookies(_server.BaseAddress).Any(c => c.Name == "pshub.session");

    public Task<HttpResponseMessage> PostJsonAsync<T>(string path, T body) =>
        Http.PostAsJsonAsync(path, body, TestContext.Current.CancellationToken);

    public Task<HttpResponseMessage> PutJsonAsync<T>(string path, T body) =>
        Http.PutAsJsonAsync(path, body, TestContext.Current.CancellationToken);

    public Task<HttpResponseMessage> DeleteAsync(string path) =>
        Http.DeleteAsync(path, TestContext.Current.CancellationToken);

    public Task<HttpResponseMessage> GetAsync(string path) =>
        Http.GetAsync(path, TestContext.Current.CancellationToken);

    public HubConnection CreateEventsConnection() => new HubConnectionBuilder()
        .WithUrl(new Uri(_server.BaseAddress, "/hubs/events"), options =>
        {
            options.Transports = HttpTransportType.LongPolling;
            options.HttpMessageHandlerFactory = _ => CreateHandler();
        })
        .Build();

    public void Dispose() => Http.Dispose();

    private SessionHandler CreateHandler() =>
        new SessionHandler(_cookies, _remoteAddress) { InnerHandler = _server.CreateHandler() };

    private sealed class SessionHandler(CookieContainer cookies, IPAddress remoteAddress) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            request.Headers.TryAddWithoutValidation(RemoteAddressHeader, remoteAddress.ToString());
            var cookieHeader = cookies.GetCookieHeader(uri);
            if (cookieHeader.Length > 0)
            {
                request.Headers.Remove("Cookie");
                request.Headers.Add("Cookie", cookieHeader);
            }

            var response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
            {
                foreach (var setCookie in setCookies)
                {
                    cookies.SetCookies(uri, setCookie);
                }
            }

            return response;
        }
    }
}
