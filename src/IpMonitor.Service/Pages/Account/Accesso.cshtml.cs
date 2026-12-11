using IpMonitor.Core.Users;
using IpMonitor.Service.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Account;

[AllowAnonymous]
public sealed class AccessoModel(UserService users) : PageModel
{
    /// <summary>Lo stesso per ogni errore: non rivela quali utenti esistono (spec accesso-utenti).</summary>
    public const string InvalidCredentials = "Utente o password non validi.";

    [BindProperty]
    public string? Utente { get; set; }

    [BindProperty]
    public string? Password { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string? Errore { get; private set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var user = await users.SignInAsync(Utente, Password, cancellationToken);
        Password = null;
        if (user is null)
        {
            Errore = InvalidCredentials;
            return Page();
        }

        await HttpContext.SignInAsync(UserClaims.CreatePrincipal(user));
        return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/");
    }
}
