using IpMonitor.Core.Data;
using IpMonitor.Core.Web;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Inventory;

/// <summary>Un nome DNS avuto dall'IP; senza <see cref="VistoFinoAl"/> è quello corrente.</summary>
public sealed record HostnameEntry(string Nome, DateTime VistoDal, DateTime? VistoFinoAl)
{
    public bool AncoraInUso => VistoFinoAl is null;
}

/// <param name="Ciclo">Inizio del ciclo di scansione (UTC).</param>
public sealed record PingResult(DateTime Ciclo, bool Riuscito, double? RttMs);

/// <param name="Riga">La stessa riga dell'elenco IP, con le stesse metriche.</param>
public sealed record IpDetail(
    IpRow Riga,
    DateTime? PrimoVisto,
    DateTime? MacVistoIl,
    double? UltimoRttMs,
    IReadOnlyList<HostnameEntry> Nomi,
    IReadOnlyList<PingResult> UltimeRisposte,
    PresenceCalendar Calendario,
    IpStatusInfo Stato,
    int WindowDays);

/// <summary>Dettaglio di un IP (spec dettaglio-ip).</summary>
public sealed class IpDetailService(IpMonitorDbContext db, IpListService list, IpStatusService status, ServerTime time)
{
    public const int RecentResults = 48;

    /// <summary>Il dettaglio dell'IP, o null se l'IP non esiste.</summary>
    public async Task<IpDetail?> LoadAsync(int ipId, CancellationToken cancellationToken = default)
    {
        var ip = await db.IpAddresses.AsNoTracking()
            .Where(i => i.Id == ipId)
            .Select(i => new { i.PrimoVisto, i.MacVistoIl, i.UltimoRttMs })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (ip is null)
        {
            return null;
        }

        // La riga viene dall'elenco: così giorni fa, presenza e tasso sono per costruzione gli stessi delle due pagine.
        var (rows, windowDays) = await list.LoadAllAsync(cancellationToken).ConfigureAwait(false);
        var row = rows.Single(r => r.Id == ipId);

        var nomi = await db.HostnameHistory.AsNoTracking()
            .Where(h => h.IpId == ipId)
            .OrderByDescending(h => h.VistoFinoAl == null)
            .ThenByDescending(h => h.VistoDal)
            .Select(h => new HostnameEntry(h.Hostname, h.VistoDal, h.VistoFinoAl))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var risposte = await db.PingSamples.AsNoTracking()
            .Where(p => p.IpId == ipId)
            .Join(db.ScanRuns, p => p.ScanRunId, r => r.Id, (p, r) => new { r.Inizio, p.Riuscito, p.RttMs })
            .OrderByDescending(x => x.Inizio)
            .Take(RecentResults)
            .Select(x => new PingResult(x.Inizio, x.Riuscito, x.RttMs))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var today = time.Today;
        var from = today.AddDays(-(PresenceCalendar.Days - 1));
        var presenza = await db.DailyPresence.AsNoTracking()
            .Where(d => d.IpId == ipId && d.Data >= from && d.Data <= today)
            .Select(d => new { d.Data, d.Scansioni, d.Risposte })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return new IpDetail(
            row,
            ip.PrimoVisto,
            ip.MacVistoIl,
            ip.UltimoRttMs,
            nomi,
            risposte,
            PresenceCalendar.Build(today, presenza.Select(d => (d.Data, d.Scansioni, d.Risposte))),
            await status.GetAsync(ipId, cancellationToken).ConfigureAwait(false),
            windowDays);
    }
}
