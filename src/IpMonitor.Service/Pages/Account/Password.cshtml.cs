using IpMonitor.Core.Users;
using IpMonitor.Service.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Account;

public sealed class PasswordModel(UserService users) : PageModel
{
    [BindProperty]
    public string? Attuale { get; set; }

    [BindProperty]
    public string? Nuova { get; set; }

    [BindProperty]
    public string? Conferma { get; set; }

    public string? Errore { get; private set; }

    public bool Obbligatorio => User.MustChangePasswordNow();

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (Nuova != Conferma)
        {
            Errore = "Le due nuove password non coincidono.";
            return Page();
        }

        UserInfo user;
        try
        {
            user = await users.ChangeOwnPasswordAsync(User.GetUserId()!.Value, Attuale, Nuova, cancellationToken);
        }
        catch (UserValidationException ex)
        {
            Errore = ex.Message;
            return Page();
        }

        // Lo stamp è cambiato: senza un nuovo cookie la sessione verrebbe chiusa.
        await HttpContext.SignInAsync(UserClaims.CreatePrincipal(user));
        TempData["Messaggio"] = "Password cambiata.";
        return Redirect("/");
    }
}
