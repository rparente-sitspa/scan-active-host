using System.Security.Claims;
using IpMonitor.Core.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace IpMonitor.Service.Web;

/// <summary>
/// A ogni richiesta (design D6): la sessione vale solo se l'utente è ancora attivo e il suo
/// security stamp non è cambiato; se vale, la scadenza di 8 ore riparte da adesso.
/// </summary>
public sealed class SessionValidator(UserService users) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var principal = context.Principal;
        var id = principal?.GetUserId();
        var user = id is null ? null : await users.FindActiveAsync(id.Value, context.HttpContext.RequestAborted);

        if (user is null || user.SecurityStamp != principal!.FindFirstValue(UserClaims.Stamp))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        context.ShouldRenew = true;
    }

    /// <summary>Accesso negato: risposta 403 con la pagina di errore, non un redirect.</summary>
    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
