namespace IpMonitor.Core.Metrics;

/// <summary>Le quattro metriche di un IP (spec metriche-ip).</summary>
/// <param name="FirstSeen">Primo ping riuscito (UTC); null se mai visto.</param>
/// <param name="LastSeen">Ultimo ping riuscito (UTC); null se mai visto.</param>
/// <param name="DaysSinceLastSeen">Giorni di calendario (fuso del server) dall'ultimo ping riuscito.</param>
/// <param name="PresenceDays">Giorni con almeno una risposta negli ultimi N giorni.</param>
/// <param name="ScannedDays">Giorni in cui l'IP è stato scansionato negli stessi N giorni.</param>
/// <param name="ResponseRatePercent">Risposte / scansioni negli ultimi N giorni; null se non è stato scansionato.</param>
public sealed record IpMetrics(
    DateTime? FirstSeen,
    DateTime? LastSeen,
    int? DaysSinceLastSeen,
    int PresenceDays,
    int ScannedDays,
    double? ResponseRatePercent)
{
    public bool NeverSeen => LastSeen is null;
}

/// <summary>Somme della presenza giornaliera di un IP negli ultimi N giorni.</summary>
public sealed record PresenceTotals(int PresenceDays, int ScannedDays, int Scans, int Responses)
{
    public static readonly PresenceTotals Empty = new(0, 0, 0, 0);

    public static PresenceTotals From(IEnumerable<(int Scansioni, int Risposte)> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        var list = days.ToList();
        return new PresenceTotals(
            list.Count(d => d.Risposte > 0),
            list.Count(d => d.Scansioni > 0),
            list.Sum(d => d.Scansioni),
            list.Sum(d => d.Risposte));
    }
}

public static class MetricsCalculator
{
    /// <summary>
    /// Calcola le metriche. I giorni senza scansioni non contano come assenze: entrano solo i giorni
    /// presenti in <paramref name="totals"/>, cioè quelli in cui il servizio ha davvero scansionato l'IP.
    /// </summary>
    public static IpMetrics Calculate(DateTime? firstSeen, DateTime? lastSeen, PresenceTotals totals, DateOnly today, TimeZoneInfo serverTimeZone)
    {
        ArgumentNullException.ThrowIfNull(totals);

        int? daysSince = lastSeen is { } last
            ? today.DayNumber - DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(last, serverTimeZone)).DayNumber
            : null;

        double? rate = totals.Scans > 0 ? 100.0 * totals.Responses / totals.Scans : null;

        return new IpMetrics(firstSeen, lastSeen, daysSince, totals.PresenceDays, totals.ScannedDays, rate);
    }
}
