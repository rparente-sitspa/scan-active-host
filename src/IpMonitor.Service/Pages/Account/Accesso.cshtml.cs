using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Account;

[AllowAnonymous]
public sealed class AccessoModel : PageModel
{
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
}
