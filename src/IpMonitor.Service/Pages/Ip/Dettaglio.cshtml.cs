using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;
using IpMonitor.Core.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Ip;

public sealed class DettaglioModel(IpDetailService details, IpStatusService status) : PageModel
{
    public IpDetail Dettaglio { get; private set; } = null!;

    public string? Errore { get; private set; }

    /// <summary>Stato, nome e nota da rimostrare nel modulo dopo un errore; altrimenti quelli salvati.</summary>
    public string StatoNelModulo { get; private set; } = string.Empty;

    public string NomeNelModulo { get; private set; } = string.Empty;

    public string? NotaNelModulo { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (await details.LoadAsync(id, cancellationToken) is not { } dettaglio)
        {
            return NotFound();
        }

        Mostra(dettaglio);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, string? stato, string? nome, string? nota, CancellationToken cancellationToken)
    {
        // Le pagine Razor non autorizzano per handler: il controllo del ruolo è qui (spec stato-ip, sola lettura per i lettori).
        if (!User.IsInRole(Roles.Amministratore))
        {
            return Forbid();
        }

        if (await details.LoadAsync(id, cancellationToken) is not { } dettaglio)
        {
            return NotFound();
        }

        IpState? nuovo = null;
        if (!string.IsNullOrEmpty(stato))
        {
            if (!IpStates.TryParseCode(stato, out var parsed))
            {
                return Rifiuta(dettaglio, "Stato non valido.", stato, nome, nota);
            }

            nuovo = parsed;
        }

        try
        {
            // Un modulo senza il campo del nome (per esempio una pagina aperta prima dell'aggiornamento) non lo cancella.
            var utente = User.Identity!.Name!;
            var esito = Request.Form.ContainsKey("Nome")
                ? await status.SaveAsync(id, nuovo, nome, nota, utente, cancellationToken)
                : await status.SaveAsync(id, nuovo, nota, utente, cancellationToken);
            TempData["Messaggio"] = esito == IpStatusSaveResult.Salvato ? "Stato salvato." : "Nessuna modifica da salvare.";
            return Redirect($"/ip/{id}");
        }
        catch (IpStatusValidationException ex)
        {
            return Rifiuta(dettaglio, ex.Message, stato, nome, nota);
        }
    }

    private void Mostra(IpDetail dettaglio)
    {
        Dettaglio = dettaglio;
        StatoNelModulo = dettaglio.Stato.Stato is { } s ? IpStates.Code(s) : string.Empty;
        NomeNelModulo = dettaglio.Stato.Nome ?? string.Empty;
        NotaNelModulo = dettaglio.Stato.Nota;
    }

    private PageResult Rifiuta(IpDetail dettaglio, string errore, string? stato, string? nome, string? nota)
    {
        Dettaglio = dettaglio;
        Errore = errore;
        StatoNelModulo = stato ?? string.Empty;
        NomeNelModulo = nome ?? string.Empty;
        NotaNelModulo = nota;
        return Page();
    }
}
