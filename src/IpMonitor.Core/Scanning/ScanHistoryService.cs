using IpMonitor.Core.Data;
using IpMonitor.Core.Settings;
using IpMonitor.Core.Web;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Scanning;

/// <summary>Una riga dello storico: un ciclo oppure un periodo senza scansioni.</summary>
public abstract record ScanHistoryEntry;

public sealed record ScanRunEntry(DateTime Inizio, DateTime? Fine, ScanOutcome? Esito, int IpControllati, int IpAttivi) : ScanHistoryEntry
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

/// <summary>Storico dei cicli per la pagina Scansioni (spec amministrazione).</summary>
public sealed class ScanHistoryService(IpMonitorDbContext db, SettingsService settings)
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
            .Select(r => new ScanRunEntry(r.Inizio, r.Fine, r.Esito, r.IpControllati, r.IpAttivi))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var interval = TimeSpan.FromMinutes((await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).IntervalMinutes);
        var threshold = interval * GapFactor;

        var rows = new List<ScanHistoryEntry>();
        for (var i = 0; i < Math.Min(runs.Count, PageSize); i++)
        {
            rows.Add(runs[i]);
            if (i + 1 < runs.Count && runs[i].Inizio - runs[i + 1].Inizio > threshold)
            {
                rows.Add(new ScanGapEntry(runs[i + 1].Inizio, runs[i].Inizio));
            }
        }

        return new ScanHistoryPage(rows, page, pages, total);
    }
}
