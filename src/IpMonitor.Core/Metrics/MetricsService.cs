using IpMonitor.Core.Data;
using IpMonitor.Core.Settings;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Metrics;

/// <summary>Carica in una sola volta le metriche di tutti gli IP, aggregando la presenza giornaliera nel database.</summary>
public sealed class MetricsService(IpMonitorDbContext db, TimeProvider time, TimeZoneInfo serverTimeZone)
{
    public async Task<int> GetWindowDaysAsync(CancellationToken cancellationToken = default) =>
        (await new SettingsService(db).LoadAsync(cancellationToken).ConfigureAwait(false)).MetricsWindowDays;

    /// <summary>Metriche per id dell'IP, sugli ultimi <paramref name="windowDays"/> giorni (oggi compreso).</summary>
    public async Task<Dictionary<int, IpMetrics>> LoadAllAsync(int windowDays, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(windowDays, 1);
        var networks = await db.Networks.AsNoTracking().Select(n => n.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        return await LoadAllAsync(networks.ToDictionary(id => id, _ => windowDays), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Metriche per id dell'IP: ogni IP sugli ultimi giorni (oggi compreso) della finestra della sua rete, come in
    /// <paramref name="windowDaysByNetwork"/>. Una query per ogni finestra diversa.
    /// </summary>
    public async Task<Dictionary<int, IpMetrics>> LoadAllAsync(IReadOnlyDictionary<int, int> windowDaysByNetwork, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(windowDaysByNetwork);
        if (windowDaysByNetwork.Values.Any(w => w < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(windowDaysByNetwork), "Ogni finestra deve essere di almeno un giorno.");
        }

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(time.GetUtcNow().UtcDateTime, serverTimeZone));
        var totals = new Dictionary<int, PresenceTotals>();

        foreach (var group in windowDaysByNetwork.GroupBy(kv => kv.Value, kv => kv.Key))
        {
            var from = today.AddDays(-(group.Key - 1));
            var networkIds = group.ToList();
            var groupTotals = await db.DailyPresence.AsNoTracking()
                .Where(d => d.Data >= from && d.Data <= today)
                .Join(db.IpAddresses.Where(i => networkIds.Contains(i.NetworkId)), d => d.IpId, i => i.Id, (d, _) => d)
                .GroupBy(d => d.IpId)
                .Select(g => new
                {
                    IpId = g.Key,
                    PresenceDays = g.Count(d => d.Risposte > 0),
                    ScannedDays = g.Count(d => d.Scansioni > 0),
                    Scans = g.Sum(d => d.Scansioni),
                    Responses = g.Sum(d => d.Risposte),
                })
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (var t in groupTotals)
            {
                totals[t.IpId] = new PresenceTotals(t.PresenceDays, t.ScannedDays, t.Scans, t.Responses);
            }
        }

        var ips = await db.IpAddresses.AsNoTracking()
            .Select(i => new { i.Id, i.PrimoVisto, i.UltimoVisto })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return ips.ToDictionary(
            i => i.Id,
            i => MetricsCalculator.Calculate(i.PrimoVisto, i.UltimoVisto, totals.GetValueOrDefault(i.Id, PresenceTotals.Empty), today, serverTimeZone));
    }
}
