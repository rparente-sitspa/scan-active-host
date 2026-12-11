using IpMonitor.Core.Scanning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Amministrazione;

/// <summary>Dettaglio di un ciclo: reti, esito di ogni IP e comando di eliminazione (spec amministrazione).</summary>
public sealed class ScansioneModel(ScanHistoryService history) : PageModel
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
}
