using System.Globalization;
using IpMonitor.Core.Scanning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Amministrazione;

/// <summary>Storico dei cicli e "Scansiona ora" (spec amministrazione). Solo amministratori: vedi la cartella.</summary>
public sealed class ScansioniModel(ScanHistoryService history, IScanControl scans) : PageModel
{
    public ScanHistoryPage Storico { get; private set; } = new([], 1, 1, 0);

    public bool InCorso => scans.IsRunning;

    public async Task OnGetAsync(int? pagina, CancellationToken cancellationToken) =>
        Storico = await history.LoadAsync(pagina ?? 1, cancellationToken);

    public IActionResult OnPostScansiona()
    {
        TempData["Messaggio"] = scans.RequestImmediateScan() == ScanRequestResult.Accepted
            ? "Scansione avviata: il nuovo ciclo compare qui sotto appena inizia."
            : "Una scansione è già in corso: non ne parte un'altra.";
        return RedirectToPage();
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
