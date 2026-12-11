using System.Globalization;
using IpMonitor.Core.Data;
using IpMonitor.Core.Scanning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Pages.Amministrazione;

/// <summary>Storico dei cicli e "Scansiona ora" sulle reti scelte (spec amministrazione). Solo amministratori: vedi la cartella.</summary>
public sealed class ScansioniModel(ScanHistoryService history, IScanControl scans, IpMonitorDbContext db) : PageModel
{
    public ScanHistoryPage Storico { get; private set; } = new([], 1, 1, 0);

    public List<Network> RetiAttive { get; private set; } = [];

    public bool InCorso => scans.IsRunning;

    public async Task OnGetAsync(int? pagina, CancellationToken cancellationToken)
    {
        Storico = await history.LoadAsync(pagina ?? 1, cancellationToken);
        RetiAttive = await db.Networks.AsNoTracking().Where(n => n.Attiva).OrderBy(n => n.Nome).ToListAsync(cancellationToken);
    }

    /// <summary>Con "Tutte le reti attive" scelta, le singole caselle non contano.</summary>
    public IActionResult OnPostScansiona(List<int> reti, bool tutte)
    {
        ArgumentNullException.ThrowIfNull(reti);
        if (!tutte && reti.Count == 0)
        {
            TempData["Messaggio"] = "Scegli almeno una rete, oppure \"Tutte le reti attive\": nessuna scansione avviata.";
            return RedirectToPage();
        }

        TempData["Messaggio"] = scans.RequestImmediateScan(tutte ? null : reti) == ScanRequestResult.Accepted
            ? "Scansione avviata: il nuovo ciclo compare qui sotto appena inizia."
            : "Una scansione è già in corso: non ne parte un'altra.";
        return RedirectToPage();
    }

    /// <summary>Le reti di un ciclo, oppure "non registrate" per i cicli di cui non si sanno.</summary>
    public static string Reti(ScanRunEntry ciclo)
    {
        ArgumentNullException.ThrowIfNull(ciclo);
        return ciclo.Reti.Count == 0 ? "non registrate" : string.Join(", ", ciclo.Reti);
    }

    /// <summary>"45 s", "2 min 5 s" o "1 h 3 min".</summary>
    public static string Durata(TimeSpan? durata) => durata switch
    {
        null => string.Empty,
        { TotalHours: >= 1 } d => string.Create(CultureInfo.InvariantCulture, $"{(int)d.TotalHours} h {d.Minutes} min"),
        { TotalMinutes: >= 1 } d => string.Create(CultureInfo.InvariantCulture, $"{d.Minutes} min {d.Seconds} s"),
        { } d => string.Create(CultureInfo.InvariantCulture, $"{d.Seconds} s"),
    };
}
