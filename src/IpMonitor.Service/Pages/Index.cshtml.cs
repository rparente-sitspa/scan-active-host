using IpMonitor.Core.Inventory;
using IpMonitor.Service.Web;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages;

/// <summary>Home con un riquadro per ogni rete scelta dall'utente (spec home).</summary>
public sealed class IndexModel(SummaryService summary, HomeNetworksService home) : PageModel
{
    public Summary Riepilogo { get; private set; } = new([], new LastScan(null, null, false));

    public IReadOnlyList<NetworkSummary> Riquadri { get; private set; } = [];

    /// <summary>L'utente ha scelto le reti; altrimenti vede quelle predefinite.</summary>
    public bool SceltaFatta { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId() ?? 0;
        Riepilogo = await summary.LoadAsync(cancellationToken);
        var reti = (await home.HomeNetworkIdsAsync(userId, cancellationToken)).ToHashSet();
        Riquadri = [.. Riepilogo.Reti.Where(r => reti.Contains(r.Id))];
        SceltaFatta = await home.HasChoiceAsync(userId, cancellationToken);
    }
}
