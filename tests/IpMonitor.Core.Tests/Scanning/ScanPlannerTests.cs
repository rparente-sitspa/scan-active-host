using IpMonitor.Core.Scanning;

namespace IpMonitor.Core.Tests.Scanning;

public class ScanPlannerTests
{
    private static readonly DateTime s_dieci = new(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan s_ora = TimeSpan.FromMinutes(60);

    [Fact]
    public void Il_ciclo_successivo_parte_un_intervallo_dopo_l_inizio_del_precedente()
    {
        Assert.Equal(s_dieci.AddHours(1), ScanPlanner.AfterCycle(s_dieci, s_ora, now: s_dieci.AddMinutes(2)));
    }

    [Fact]
    public void Un_ciclo_piu_lungo_dell_intervallo_salta_il_ciclo_che_non_e_potuto_partire()
    {
        Assert.Equal(s_dieci.AddHours(2), ScanPlanner.AfterCycle(s_dieci, s_ora, now: s_dieci.AddMinutes(70)));
    }

    [Fact]
    public void Un_ciclo_che_finisce_esattamente_alla_scadenza_salta_quel_ciclo()
    {
        Assert.Equal(s_dieci.AddHours(2), ScanPlanner.AfterCycle(s_dieci, s_ora, now: s_dieci.AddHours(1)));
    }
}
