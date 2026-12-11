using IpMonitor.Core.Users;
using IpMonitor.Service.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Amministrazione;

/// <summary>Gestione degli utenti (spec accesso-utenti). Solo amministratori: vedi la cartella.</summary>
public sealed class UtentiModel(UserService users) : PageModel
{
    public List<UserRow> Elenco { get; private set; } = [];

    public string? Errore { get; private set; }

    [BindProperty]
    public string? Utente { get; set; }

    [BindProperty]
    public string? Ruolo { get; set; } = Roles.Lettore;

    [BindProperty]
    public string? PasswordIniziale { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Elenco = await users.ListAsync(cancellationToken);

    public Task<IActionResult> OnPostCreaAsync(CancellationToken cancellationToken) =>
        RunAsync(() => users.CreateAsync(Utente, Ruolo, PasswordIniziale, cancellationToken), $"Utente {Utente?.Trim()} creato: al primo accesso dovrà cambiare la password.", cancellationToken);

    public Task<IActionResult> OnPostRuoloAsync(int id, string? ruolo, CancellationToken cancellationToken) =>
        RunAsync(() => users.SetRoleAsync(id, ruolo, cancellationToken), "Ruolo aggiornato.", cancellationToken);

    public Task<IActionResult> OnPostAttivoAsync(int id, bool attivo, CancellationToken cancellationToken) =>
        RunAsync(() => users.SetActiveAsync(id, attivo, User.GetUserId()!.Value, cancellationToken), attivo ? "Utente riattivato." : "Utente disattivato.", cancellationToken);

    public Task<IActionResult> OnPostReimpostaAsync(int id, string? nuovaPassword, CancellationToken cancellationToken) =>
        RunAsync(() => users.ResetPasswordAsync(id, nuovaPassword, cancellationToken), "Password reimpostata: l'utente dovrà cambiarla al prossimo accesso.", cancellationToken);

    private async Task<IActionResult> RunAsync(Func<Task> action, string message, CancellationToken cancellationToken)
    {
        try
        {
            await action();
        }
        catch (UserValidationException ex)
        {
            Errore = ex.Message;
            PasswordIniziale = null;
            Elenco = await users.ListAsync(cancellationToken);
            return Page();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        TempData["Messaggio"] = message;
        return RedirectToPage();
    }
}
