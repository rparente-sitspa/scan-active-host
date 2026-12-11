using IpMonitor.Core.Data;
using IpMonitor.Core.Settings;
using IpMonitor.Core.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IpMonitor.Core.Scanning;

/// <summary>Una riga dello storico: un ciclo oppure un periodo senza scansioni.</summary>
public abstract record ScanHistoryEntry;

/// <summary>Un ciclo dello storico. <see cref="Reti"/> è vuoto se le reti non sono registrate né ricavabili dai campioni.</summary>
public sealed record ScanRunEntry(int Id, DateTime Inizio, DateTime? Fine, ScanOutcome? Esito, int IpControllati, int IpAttivi, IReadOnlyList<string> Reti)
    : ScanHistoryEntry
{
    public bool InCorso => Esito is null;

    public TimeSpan? Durata => Fine - Inizio;
}

/// <summary>Due cicli consecutivi troppo distanti: tra l'inizio dell'uno e quello del successivo non si è scansionato.</summary>
public sealed record ScanGapEntry(DateTime Dal, DateTime Al) : ScanHistoryEntry
{
    /// <summary>"Nessuna scansione dalle 20:00 alle 07:00", con le date se il buco copre più di una notte.</summary>
    public string Describe(ServerTime time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var giorni = DateOnly.FromDateTime(time.ToLocal(Al)).DayNumber - DateOnly.FromDateTime(time.ToLocal(Dal)).DayNumber;
        return giorni <= 1
            ? $"Nessuna scansione dalle {time.FormatTime(Dal)} alle {time.FormatTime(Al)}"
            : $"Nessuna scansione dal {time.Format(Dal)} al {time.Format(Al)}";
    }
}

public sealed record ScanHistoryPage(IReadOnlyList<ScanHistoryEntry> Righe, int Pagina, int Pagine, int Totale);

/// <summary>Una rete in un ciclo: IP controllati e IP che hanno risposto.</summary>
public sealed record ScanRunNetworkResult(int Id, string Nome, string Cidr, int Controllati, int Risposte);

/// <summary>L'esito di un IP in un ciclo.</summary>
public sealed record ScanRunIpResult(int IpId, string Indirizzo, string Rete, bool Riuscito, double? RttMs);

/// <summary>
/// Il dettaglio di un ciclo. <see cref="CampioniScaduti"/>: i risultati per IP sono stati cancellati dalla conservazione.
/// <see cref="Eliminabile"/>: il ciclo è concluso ed entro la conservazione.
/// </summary>
public sealed record ScanRunDetail(
    ScanRunEntry Ciclo,
    IReadOnlyList<ScanRunNetworkResult> Reti,
    IReadOnlyList<ScanRunIpResult> Ip,
    bool CampioniScaduti,
    bool Eliminabile);

public enum ScanDeleteResult
{
    Deleted,
    NotFound,

    /// <summary>Il ciclo non è concluso oppure ne è in corso un altro.</summary>
    ScanRunning,

    /// <summary>Il ciclo è più vecchio della conservazione: i suoi campioni non ci sono più.</summary>
    Expired,
}

/// <summary>Storico, dettaglio ed eliminazione dei cicli per la pagina Scansioni (spec amministrazione e storico-ip, design D18).</summary>
public sealed partial class ScanHistoryService(
    IpMonitorDbContext db,
    SettingsService settings,
    IScanControl scans,
    TimeProvider time,
    TimeZoneInfo serverTimeZone,
    ILogger<ScanHistoryService> logger)
{
    public const int PageSize = 50;

    /// <summary>Oltre questo multiplo dell'intervallo tra due cicli compare la riga del buco.</summary>
    public const double GapFactor = 1.5;

    public async Task<ScanHistoryPage> LoadAsync(int page, CancellationToken cancellationToken = default)
    {
        var total = await db.ScanRuns.CountAsync(cancellationToken).ConfigureAwait(false);
        var pages = Math.Max(1, (total + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 1, pages);

        // Un ciclo in più, il primo della pagina dopo, per sapere se c'è un buco dopo l'ultimo di questa.
        var runs = await db.ScanRuns.AsNoTracking()
            .OrderByDescending(r => r.Inizio)
            .Skip((page - 1) * PageSize)
            .Take(PageSize + 1)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var names = await NetworkNamesAsync([.. runs.Select(r => r.Id)], cancellationToken).ConfigureAwait(false);

        var interval = await settings.ShortestActiveIntervalAsync(cancellationToken).ConfigureAwait(false);
        var threshold = interval * GapFactor;

        var rows = new List<ScanHistoryEntry>();
        for (var i = 0; i < Math.Min(runs.Count, PageSize); i++)
        {
            rows.Add(Entry(runs[i], names));
            if (i + 1 < runs.Count && runs[i].Inizio - runs[i + 1].Inizio > threshold)
            {
                rows.Add(new ScanGapEntry(runs[i + 1].Inizio, runs[i].Inizio));
            }
        }

        return new ScanHistoryPage(rows, page, pages, total);
    }

    /// <summary>Il dettaglio di un ciclo, oppure null se non esiste.</summary>
    public async Task<ScanRunDetail?> LoadDetailAsync(int id, CancellationToken cancellationToken = default)
    {
        var run = await db.ScanRuns.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false);
        if (run is null)
        {
            return null;
        }

        var entry = Entry(run, await NetworkNamesAsync([id], cancellationToken).ConfigureAwait(false));
        var samples = await db.PingSamples.AsNoTracking()
            .Where(p => p.ScanRunId == id)
            .Join(db.IpAddresses, p => p.IpId, i => i.Id, (p, i) => new { i.Id, i.Indirizzo, i.IndirizzoNum, i.NetworkId, p.Riuscito, p.RttMs })
            .OrderBy(x => x.IndirizzoNum)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var registered = await db.ScanRunNetworks.Where(r => r.ScanRunId == id).Select(r => r.NetworkId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var networkIds = registered.Union(samples.Select(s => s.NetworkId)).ToList();
        var networks = await db.Networks.AsNoTracking().Where(n => networkIds.Contains(n.Id))
            .ToDictionaryAsync(n => n.Id, cancellationToken).ConfigureAwait(false);

        var perNetwork = networks.Values
            .Select(n => new ScanRunNetworkResult(
                n.Id,
                n.Nome,
                n.Cidr,
                samples.Count(s => s.NetworkId == n.Id),
                samples.Count(s => s.NetworkId == n.Id && s.Riuscito)))
            .OrderBy(n => n.Nome, StringComparer.CurrentCulture)
            .ToList();
        var perIp = samples.ConvertAll(s => new ScanRunIpResult(s.Id, s.Indirizzo, networks[s.NetworkId].Nome, s.Riuscito, s.RttMs));

        var expired = run.Inizio < await RetentionCutoffAsync(run.Id, cancellationToken).ConfigureAwait(false);
        return new ScanRunDetail(entry, perNetwork, perIp, CampioniScaduti: expired && perIp.Count == 0, Eliminabile: !entry.InCorso && !expired);
    }

    /// <summary>
    /// Elimina un ciclo concluso ed entro la conservazione, tutto in una transazione e mentre nessun ciclo è in corso:
    /// toglie la sua parte di presenza giornaliera e ricalcola primo e ultimo collegamento degli IP che hanno risposto.
    /// </summary>
    public async Task<ScanDeleteResult> DeleteAsync(int id, string user, CancellationToken cancellationToken = default)
    {
        var result = ScanDeleteResult.ScanRunning;
        await scans.TryRunExclusiveAsync(
            async ct => result = await DeleteRunAsync(id, user, ct).ConfigureAwait(false),
            cancellationToken).ConfigureAwait(false);
        return result;
    }

    private async Task<ScanDeleteResult> DeleteRunAsync(int id, string user, CancellationToken cancellationToken)
    {
        var run = await db.ScanRuns.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false);
        if (run is null)
        {
            return ScanDeleteResult.NotFound;
        }

        if (run.Esito is null)
        {
            return ScanDeleteResult.ScanRunning;
        }

        if (run.Inizio < await RetentionCutoffAsync(run.Id, cancellationToken).ConfigureAwait(false))
        {
            return ScanDeleteResult.Expired;
        }

        var samples = await db.PingSamples.AsNoTracking().Where(p => p.ScanRunId == id)
            .Select(p => new { p.IpId, p.Riuscito })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var sampled = samples.ConvertAll(s => s.IpId);
        var responded = samples.Where(s => s.Riuscito).Select(s => s.IpId).ToList();
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(run.Inizio, serverTimeZone));

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        var presence = await db.DailyPresence.Where(d => d.Data == day && sampled.Contains(d.IpId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var respondedSet = responded.ToHashSet();
        foreach (var row in presence)
        {
            row.Scansioni = Math.Max(0, row.Scansioni - 1);
            row.Risposte = Math.Max(0, row.Risposte - (respondedSet.Contains(row.IpId) ? 1 : 0));
            if (row.Scansioni == 0)
            {
                db.DailyPresence.Remove(row);
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await db.PingSamples.Where(p => p.ScanRunId == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.ScanRunNetworks.Where(r => r.ScanRunId == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.ScanRuns.Where(r => r.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        await RecomputeAsync(responded, run.Inizio, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        LogRunDeleted(id, run.Inizio, user, samples.Count);
        return ScanDeleteResult.Deleted;
    }

    /// <summary>
    /// Primo e ultimo collegamento degli IP che hanno risposto nel ciclo eliminato, dai dati rimasti. Si toccano solo
    /// i valori che venivano da quel ciclo. Se resta solo la presenza giornaliera, l'ultimo collegamento è la mezzanotte
    /// dell'ultimo giorno con risposte, senza RTT. Nome DNS e MAC non cambiano.
    /// </summary>
    private async Task RecomputeAsync(List<int> ipIds, DateTime deletedStart, CancellationToken cancellationToken)
    {
        if (ipIds.Count == 0)
        {
            return;
        }

        var ips = await db.IpAddresses.Where(i => ipIds.Contains(i.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
        var remaining = await db.IpAddresses.AsNoTracking()
            .Where(i => ipIds.Contains(i.Id))
            .Select(i => new
            {
                i.Id,
                Ultimo = db.PingSamples.Where(p => p.IpId == i.Id && p.Riuscito)
                    .Join(db.ScanRuns, p => p.ScanRunId, r => r.Id, (p, r) => (DateTime?)r.Inizio).Max(),
                Primo = db.PingSamples.Where(p => p.IpId == i.Id && p.Riuscito)
                    .Join(db.ScanRuns, p => p.ScanRunId, r => r.Id, (p, r) => (DateTime?)r.Inizio).Min(),
                Rtt = db.PingSamples.Where(p => p.IpId == i.Id && p.Riuscito)
                    .Join(db.ScanRuns, p => p.ScanRunId, r => r.Id, (p, r) => new { r.Inizio, p.RttMs })
                    .OrderByDescending(x => x.Inizio).Select(x => x.RttMs).FirstOrDefault(),
                Giorno = db.DailyPresence.Where(d => d.IpId == i.Id && d.Risposte > 0).Max(d => (DateOnly?)d.Data),
            })
            .ToDictionaryAsync(x => x.Id, cancellationToken).ConfigureAwait(false);

        foreach (var ip in ips)
        {
            var data = remaining[ip.Id];
            if (ip.UltimoVisto == deletedStart)
            {
                (ip.UltimoVisto, ip.UltimoRttMs) = (data.Ultimo, data.Giorno) switch
                {
                    ({ } last, _) => (last, data.Rtt),
                    (null, { } giorno) => (TimeZoneInfo.ConvertTimeToUtc(giorno.ToDateTime(TimeOnly.MinValue), serverTimeZone), (double?)null),
                    _ => ((DateTime?)null, (double?)null),
                };
            }

            if (ip.PrimoVisto == deletedStart || ip.UltimoVisto is null)
            {
                ip.PrimoVisto = data.Primo;
            }
        }
    }

    /// <summary>
    /// Il limite della conservazione per un ciclo: la più breve tra le sue reti (registrate o, per i cicli precedenti
    /// alla registrazione, quelle degli IP campionati), o la predefinita se non se ne conosce nessuna.
    /// </summary>
    private async Task<DateTime> RetentionCutoffAsync(int runId, CancellationToken cancellationToken)
    {
        var networkIds = await db.ScanRunNetworks.AsNoTracking()
            .Where(r => r.ScanRunId == runId)
            .Select(r => r.NetworkId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (networkIds.Count == 0)
        {
            networkIds = await db.PingSamples.AsNoTracking()
                .Where(p => p.ScanRunId == runId)
                .Join(db.IpAddresses, p => p.IpId, i => i.Id, (p, i) => i.NetworkId)
                .Distinct()
                .ToListAsync(cancellationToken).ConfigureAwait(false);
        }

        var perNetwork = await settings.LoadForNetworksAsync(cancellationToken).ConfigureAwait(false);
        var retentions = networkIds.Where(perNetwork.ContainsKey).Select(id => perNetwork[id].RetentionDays).ToList();
        var retention = retentions.Count > 0
            ? retentions.Min()
            : (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).RetentionDays;
        return time.GetUtcNow().UtcDateTime.AddDays(-retention);
    }

    private static ScanRunEntry Entry(ScanRun run, Dictionary<int, IReadOnlyList<string>> names) =>
        new(run.Id, run.Inizio, run.Fine, run.Esito, run.IpControllati, run.IpAttivi, names.GetValueOrDefault(run.Id, []));

    /// <summary>
    /// Le reti di ogni ciclo, in ordine di nome: quelle registrate oppure, per i cicli precedenti alla registrazione,
    /// quelle degli IP campionati.
    /// </summary>
    private async Task<Dictionary<int, IReadOnlyList<string>>> NetworkNamesAsync(List<int> runIds, CancellationToken cancellationToken)
    {
        var registered = await db.ScanRunNetworks.AsNoTracking()
            .Where(r => runIds.Contains(r.ScanRunId))
            .Join(db.Networks, r => r.NetworkId, n => n.Id, (r, n) => new { r.ScanRunId, n.Nome })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var missing = runIds.Except(registered.Select(r => r.ScanRunId)).ToList();
        var derived = missing.Count == 0
            ? []
            : await db.PingSamples.AsNoTracking()
                .Where(p => missing.Contains(p.ScanRunId))
                .Join(db.IpAddresses, p => p.IpId, i => i.Id, (p, i) => new { p.ScanRunId, i.NetworkId })
                .Distinct()
                .Join(db.Networks, x => x.NetworkId, n => n.Id, (x, n) => new { x.ScanRunId, n.Nome })
                .ToListAsync(cancellationToken).ConfigureAwait(false);

        return registered.Concat(derived)
            .GroupBy(x => x.ScanRunId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<string>)[.. g.Select(x => x.Nome).Distinct().OrderBy(n => n, StringComparer.CurrentCulture)]);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ciclo {RunId} del {Inizio:u} eliminato da {Utente}: {Campioni} campioni cancellati")]
    private partial void LogRunDeleted(int runId, DateTime inizio, string utente, int campioni);
}
