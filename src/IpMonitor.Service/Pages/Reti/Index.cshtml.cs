using IpMonitor.Core.Inventory;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Reti;

/// <summary>Tab Reti: tutte le reti con IP usati e liberi (spec riepilogo-reti). Aperto a ogni utente.</summary>
public sealed class IndexModel(SummaryService summary) : PageModel
{
    public Summary Riepilogo { get; private set; } = new([], new LastScan(null, null, false));

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Riepilogo = await summary.LoadAsync(cancellationToken);
}
