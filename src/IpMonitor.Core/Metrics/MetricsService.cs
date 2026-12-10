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

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(time.GetUtcNow().UtcDateTime, serverTimeZone));
        var from = today.AddDays(-(windowDays - 1));

        var totals = await db.DailyPresence.AsNoTracking()
            .Where(d => d.Data >= from && d.Data <= today)
            .GroupBy(d => d.IpId)
            .Select(g => new
            {
                IpId = g.Key,
                PresenceDays = g.Count(d => d.Risposte > 0),
                ScannedDays = g.Count(d => d.Scansioni > 0),
                Scans = g.Sum(d => d.Scansioni),
                Responses = g.Sum(d => d.Risposte),
            })
            .ToDictionaryAsync(t => t.IpId, t => new PresenceTotals(t.PresenceDays, t.ScannedDays, t.Scans, t.Responses), cancellationToken)
            .ConfigureAwait(false);

        var ips = await db.IpAddresses.AsNoTracking()
            .Select(i => new { i.Id, i.PrimoVisto, i.UltimoVisto })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return ips.ToDictionary(
            i => i.Id,
            i => MetricsCalculator.Calculate(i.PrimoVisto, i.UltimoVisto, totals.GetValueOrDefault(i.Id, PresenceTotals.Empty), today, serverTimeZone));
    }
}
