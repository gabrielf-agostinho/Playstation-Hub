using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;

namespace PlayStationHub.Api.Security;

internal static class SessionSignIn
{
    public static Task SignInAsync(HttpContext context, string method, string stamp)
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, HubClaims.AdministratorName),
                new Claim(HubClaims.SessionMethod, method),
                new Claim(HubClaims.SessionStamp, stamp),
            ],
            HubClaims.AuthenticationScheme);

        return context.SignInAsync(
            HubClaims.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = method == SessionMethods.Password });
    }
}
