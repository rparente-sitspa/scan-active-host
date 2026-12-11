using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;
using IpMonitor.Service.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Pages.Home;

/// <summary>Scelta delle reti della propria home, per ogni utente (spec home).</summary>
public sealed class RetiModel(HomeNetworksService home, IpMonitorDbContext db) : PageModel
{
    public List<Network> Elenco { get; private set; } = [];

    [BindProperty]
    public List<int> Reti { get; set; } = [];

    public string? Errore { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
        Reti = [.. await home.HomeNetworkIdsAsync(UserId, cancellationToken)];
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        try
        {
            await home.SaveAsync(UserId, Reti, cancellationToken);
        }
        catch (HomeNetworksValidationException ex)
        {
            Errore = ex.Message;
            await LoadAsync(cancellationToken);
            return Page();
        }

        TempData["Messaggio"] = Reti.Count == 0
            ? $"Nessuna rete scelta: la home mostra le prime {HomeNetworksService.MaxNetworks} reti attive."
            : "Reti della home salvate.";
        return Redirect("/");
    }

    private int UserId => User.GetUserId() ?? 0;

    private async Task LoadAsync(CancellationToken cancellationToken) =>
        Elenco = await db.Networks.AsNoTracking().OrderBy(n => n.Nome).ToListAsync(cancellationToken);
}
