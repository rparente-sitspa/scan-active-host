using System.Globalization;
using System.Security.Claims;
using IpMonitor.Core.Users;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace IpMonitor.Service.Web;

/// <summary>Le informazioni dell'utente salvate nel cookie di sessione.</summary>
public static class UserClaims
{
    public const string Stamp = "ipmonitor:stamp";
    public const string MustChangePassword = "ipmonitor:deve_cambiare_password";

    public static ClaimsPrincipal CreatePrincipal(UserInfo user)
    {
        ArgumentNullException.ThrowIfNull(user);
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.Utente),
            new(ClaimTypes.Role, user.Ruolo),
            new(Stamp, user.SecurityStamp),
        ];
        if (user.DeveCambiarePassword)
        {
            claims.Add(new Claim(MustChangePassword, "true"));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    public static int? GetUserId(this ClaimsPrincipal principal) =>
        int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;

    public static bool MustChangePasswordNow(this ClaimsPrincipal principal) =>
        principal?.HasClaim(MustChangePassword, "true") == true;
}
