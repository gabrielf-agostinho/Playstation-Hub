namespace PlayStationHub.Api.Security;

internal static class HubClaims
{
    public const string AuthenticationScheme = "PSHubSession";
    public const string CookieName = "pshub.session";
    public const string SessionMethod = "pshub:method";
    public const string SessionStamp = "pshub:stamp";
    public const string AdministratorName = "administrator";
}

internal static class SessionMethods
{
    public const string Password = "password";
    public const string Desktop = "desktop";
}
