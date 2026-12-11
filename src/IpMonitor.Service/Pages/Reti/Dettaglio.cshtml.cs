using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Pages.Reti;

/// <summary>
/// Dettaglio di una rete (spec riepilogo-reti). Aperto a ogni utente; attivazione e disattivazione
/// solo per l'amministratore, controllate nell'handler (design D7).
/// </summary>
public sealed class DettaglioModel(SummaryService summary, NetworkService networks, IpMonitorDbContext db) : PageModel
{
    public NetworkSummary? Rete { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        Rete = (await summary.LoadAsync(cancellationToken)).Rete(id);
        return Rete is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnPostAttivaAsync(int id, bool attiva, CancellationToken cancellationToken)
    {
        if (!User.IsInRole(Roles.Amministratore))
        {
            return Forbid();
        }

        try
        {
            await networks.SetActiveAsync(id, attiva, cancellationToken);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        var nome = await db.Networks.Where(n => n.Id == id).Select(n => n.Nome).SingleAsync(cancellationToken);
        TempData["Messaggio"] = attiva
            ? $"Rete {nome} riattivata: sarà scansionata dal prossimo ciclo."
            : $"Rete {nome} disattivata: non viene più scansionata, ma i suoi IP restano nell'elenco.";
        return Redirect($"/reti/{id}");
    }
}
