using IpMonitor.Core.Data;
using IpMonitor.Core.Settings;
using IpMonitor.Core.Web;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Inventory;

public sealed record NetworkSummary(
    int Id,
    string Nome,
    string Cidr,
    string? Descrizione,
    bool Attiva,
    bool CollegataAlServer,
    NetworkUsage Uso);

/// <param name="Inizio">Inizio dell'ultimo ciclo (UTC); null se non ce n'è mai stato uno.</param>
/// <param name="Ferma">L'ultimo ciclo è iniziato più del doppio dell'intervallo più breve tra le reti attive fa.</param>
public sealed record LastScan(DateTime? Inizio, ScanOutcome? Esito, bool Ferma)
{
    public bool InCorso => Inizio is not null && Esito is null;

    /// <summary>"oggi 14:00, ok", "in corso, iniziata oggi 14:00" o "nessuna scansione eseguita".</summary>
    public string Describe(ServerTime time)
    {
        ArgumentNullException.ThrowIfNull(time);

        if (Inizio is not { } inizio)
        {
            return "nessuna scansione eseguita";
        }

        var quando = DateOnly.FromDateTime(time.ToLocal(inizio)) == time.Today
            ? $"oggi {time.FormatTime(inizio)}"
            : time.Format(inizio);

        return Esito switch
        {
            null => $"in corso, iniziata {quando}",
            ScanOutcome.Ok => $"{quando}, ok",
            ScanOutcome.Errore => $"{quando}, errore",
            ScanOutcome.Interrotto => $"{quando}, interrotto",
            _ => quando,
        };
    }
}

public sealed record Summary(IReadOnlyList<NetworkSummary> Reti, LastScan UltimaScansione);

/// <summary>Le reti con IP usati e liberi, e l'ultima scansione: i dati della home (spec home).</summary>
public sealed class SummaryService(IpMonitorDbContext db, IpListService list, SettingsService settings, TimeProvider time)
{
    public async Task<Summary> LoadAsync(CancellationToken cancellationToken = default)
    {
        var rows = await list.LoadAllAsync(cancellationToken).ConfigureAwait(false);

        var networks = await db.Networks.AsNoTracking()
            .OrderBy(n => n.Nome)
            .Select(n => new { n.Id, n.Nome, n.Cidr, n.Descrizione, n.Attiva, n.CollegataAlServer })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var reti = networks
            .Select(n => new NetworkSummary(
                n.Id,
                n.Nome,
                n.Cidr,
                n.Descrizione,
                n.Attiva,
                n.CollegataAlServer,
                NetworkUsage.Compute(n.Id, n.Cidr, rows)))
            .ToList();

        return new Summary(reti, await LoadLastScanAsync(cancellationToken).ConfigureAwait(false));
    }

    private async Task<LastScan> LoadLastScanAsync(CancellationToken cancellationToken)
    {
        var last = await db.ScanRuns.AsNoTracking()
            .OrderByDescending(r => r.Inizio)
            .Select(r => new { r.Inizio, r.Esito })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        if (last is null)
        {
            return new LastScan(null, null, Ferma: false);
        }

        var interval = await settings.ShortestActiveIntervalAsync(cancellationToken).ConfigureAwait(false);
        var ferma = time.GetUtcNow().UtcDateTime - last.Inizio > 2 * interval;
        return new LastScan(last.Inizio, last.Esito, ferma);
    }
}
