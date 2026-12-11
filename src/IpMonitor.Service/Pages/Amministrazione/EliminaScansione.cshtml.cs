using IpMonitor.Core.Scanning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Amministrazione;

/// <summary>Conferma ed eliminazione di un ciclo (spec amministrazione, design D18).</summary>
public sealed class EliminaScansioneModel(ScanHistoryService history) : PageModel
{
    public ScanRunDetail Dettaglio { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (await history.LoadDetailAsync(id, cancellationToken) is not { } dettaglio)
        {
            return NotFound();
        }

        Dettaglio = dettaglio;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        var esito = await history.DeleteAsync(id, User.Identity?.Name ?? "?", cancellationToken);
        if (esito == ScanDeleteResult.NotFound)
        {
            return NotFound();
        }

        TempData["Messaggio"] = esito switch
        {
            ScanDeleteResult.Deleted => "Scansione eliminata.",
            ScanDeleteResult.ScanRunning => "Una scansione è in corso: riprova quando è finita.",
            _ => "Questa scansione è più vecchia del periodo di conservazione: non si può eliminare.",
        };
        return esito == ScanDeleteResult.Deleted ? Redirect("/scansioni") : Redirect($"/scansioni/{id}");
    }
}
