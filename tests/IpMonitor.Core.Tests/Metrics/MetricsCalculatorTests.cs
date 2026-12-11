using IpMonitor.Core.Metrics;

namespace IpMonitor.Core.Tests.Metrics;

public class MetricsCalculatorTests
{
    private static readonly TimeZoneInfo s_fuso = TimeZoneInfo.CreateCustomTimeZone("Test+1", TimeSpan.FromHours(1), "Test+1", "Test+1");
    private static readonly DateOnly s_oggi = new(2026, 12, 10);

    private static DateTime Utc(int giorno, int ora) => new(2026, 12, giorno, ora, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Ip_visto_di_recente()
    {
        var m = MetricsCalculator.Calculate(Utc(1, 9), Utc(7, 13), PresenceTotals.Empty, s_oggi, s_fuso);

        Assert.Equal(Utc(7, 13), m.LastSeen); // 14:00 ora del server
        Assert.Equal(3, m.DaysSinceLastSeen);
    }

    [Fact]
    public void Ip_mai_visto()
    {
        var m = MetricsCalculator.Calculate(null, null, PresenceTotals.Empty, s_oggi, s_fuso);

        Assert.True(m.NeverSeen);
        Assert.Null(m.LastSeen);
        Assert.Null(m.FirstSeen);
        Assert.Null(m.DaysSinceLastSeen);
    }

    [Fact]
    public void Primo_collegamento()
    {
        var m = MetricsCalculator.Calculate(Utc(9, 9), Utc(10, 8), PresenceTotals.Empty, s_oggi, s_fuso);

        Assert.Equal(Utc(9, 9), m.FirstSeen);
        Assert.False(m.NeverSeen);
    }

    [Fact]
    public void Dispositivo_a_giorni_alterni()
    {
        var righe = Enumerable.Range(0, 30).Select(i => (Scansioni: 24, Risposte: i % 2 == 0 ? 6 : 0));

        var m = MetricsCalculator.Calculate(Utc(1, 9), Utc(10, 8), PresenceTotals.From(righe), s_oggi, s_fuso);

        Assert.Equal((15, 30), (m.PresenceDays, m.ScannedDays));
    }

    [Fact]
    public void Servizio_fermo_per_una_settimana_non_penalizza_l_ip()
    {
        var righe = Enumerable.Range(0, 23).Select(_ => (Scansioni: 24, Risposte: 3));

        var m = MetricsCalculator.Calculate(Utc(1, 9), Utc(10, 8), PresenceTotals.From(righe), s_oggi, s_fuso);

        Assert.Equal((23, 23), (m.PresenceDays, m.ScannedDays));
    }

    [Fact]
    public void Server_sempre_acceso()
    {
        var righe = Enumerable.Range(0, 30).Select(_ => (Scansioni: 24, Risposte: 24));

        var m = MetricsCalculator.Calculate(Utc(1, 9), Utc(10, 8), PresenceTotals.From(righe), s_oggi, s_fuso);

        Assert.Equal(100.0, m.ResponseRatePercent);
    }

    [Fact]
    public void Pc_usato_poche_ore()
    {
        var righe = Enumerable.Range(0, 30).Select(_ => (Scansioni: 24, Risposte: 4));

        var m = MetricsCalculator.Calculate(Utc(1, 9), Utc(10, 8), PresenceTotals.From(righe), s_oggi, s_fuso);

        Assert.NotNull(m.ResponseRatePercent);
        Assert.Equal(16.7, m.ResponseRatePercent.Value, precision: 1);
    }

    [Fact]
    public void Senza_scansioni_nel_periodo_il_tasso_non_e_disponibile()
    {
        var m = MetricsCalculator.Calculate(Utc(1, 9), Utc(1, 9), PresenceTotals.Empty, s_oggi, s_fuso);

        Assert.Null(m.ResponseRatePercent);
        Assert.Equal((0, 0), (m.PresenceDays, m.ScannedDays));
    }
}
