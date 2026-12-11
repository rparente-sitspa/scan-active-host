using IpMonitor.Core.Data;
using IpMonitor.Core.Scanning;
using IpMonitor.Core.Settings;
using IpMonitor.Core.Tests.Inventory;

namespace IpMonitor.Core.Tests.Scanning;

public class ScanHistoryServiceTests
{
    private static async Task CicliAsync(Scenario s, params ScanRun[] cicli)
    {
        await using var db = s.Database.CreateContext();
        db.ScanRuns.AddRange(cicli);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<ScanHistoryPage> PaginaAsync(Scenario s, int pagina = 1)
    {
        await using var db = s.Database.CreateContext();
        return await new ScanHistoryService(db, new SettingsService(db)).LoadAsync(pagina, TestContext.Current.CancellationToken);
    }

    private static ScanRun Ciclo(DateTime inizio, int minuti = 2) =>
        new() { Inizio = inizio, Fine = inizio.AddMinutes(minuti), Esito = ScanOutcome.Ok, IpControllati = 254, IpAttivi = 40 };

    [Fact]
    public async Task Elenca_i_cicli_dal_piu_recente_50_per_pagina()
    {
        await using var s = await Scenario.CreateAsync();
        await CicliAsync(s, [.. Enumerable.Range(0, 120).Select(h => Ciclo(Scenario.Adesso.UtcDateTime.AddHours(-h)))]);

        var prima = await PaginaAsync(s);
        var terza = await PaginaAsync(s, 3);

        Assert.Equal((1, 3, 120), (prima.Pagina, prima.Pagine, prima.Totale));
        var cicli = prima.Righe.OfType<ScanRunEntry>().ToList();
        Assert.Equal(50, cicli.Count);
        Assert.Equal(Scenario.Adesso.UtcDateTime, cicli[0].Inizio);
        Assert.Equal(Scenario.Adesso.UtcDateTime.AddHours(-49), cicli[^1].Inizio);
        Assert.Equal(20, terza.Righe.Count);
        Assert.DoesNotContain(prima.Righe, r => r is ScanGapEntry);
    }

    [Fact]
    public async Task Una_pagina_fuori_intervallo_diventa_l_ultima_o_la_prima()
    {
        await using var s = await Scenario.CreateAsync();
        await CicliAsync(s, Ciclo(Scenario.Adesso.UtcDateTime));

        Assert.Equal(1, (await PaginaAsync(s, 9)).Pagina);
        Assert.Equal(1, (await PaginaAsync(s, -1)).Pagina);
        Assert.Equal((1, 1, 0), await Vuota());

        async Task<(int, int, int)> Vuota()
        {
            await using var vuoto = await Scenario.CreateAsync();
            var p = await PaginaAsync(vuoto);
            return (p.Pagina, p.Pagine, p.Righe.Count);
        }
    }

    [Fact]
    public async Task Mostra_durata_esito_e_conteggi()
    {
        await using var s = await Scenario.CreateAsync();
        await CicliAsync(s, Ciclo(Scenario.Adesso.UtcDateTime, minuti: 3));

        var ciclo = Assert.IsType<ScanRunEntry>(Assert.Single((await PaginaAsync(s)).Righe));

        Assert.Equal(TimeSpan.FromMinutes(3), ciclo.Durata);
        Assert.Equal((ScanOutcome.Ok, 254, 40), (ciclo.Esito, ciclo.IpControllati, ciclo.IpAttivi));
        Assert.False(ciclo.InCorso);
    }

    [Fact]
    public async Task Un_ciclo_in_corso_non_ha_fine_ne_durata()
    {
        await using var s = await Scenario.CreateAsync();
        await CicliAsync(s, new ScanRun { Inizio = Scenario.Adesso.UtcDateTime });

        var ciclo = Assert.IsType<ScanRunEntry>(Assert.Single((await PaginaAsync(s)).Righe));

        Assert.True(ciclo.InCorso);
        Assert.Null(ciclo.Fine);
        Assert.Null(ciclo.Durata);
    }

    [Fact]
    public async Task Segnala_il_buco_quando_due_cicli_distano_piu_di_una_volta_e_mezza_l_intervallo()
    {
        await using var s = await Scenario.CreateAsync();
        // Nel fuso +1 dello scenario: 20:00 di ieri, 07:00, 08:30 e 10:00 di oggi. Intervallo 60 minuti, soglia 90.
        var ieri20 = new DateTime(2026, 12, 9, 19, 0, 0, DateTimeKind.Utc);
        var oggi07 = new DateTime(2026, 12, 10, 6, 0, 0, DateTimeKind.Utc);
        await CicliAsync(s, Ciclo(ieri20), Ciclo(oggi07), Ciclo(oggi07.AddMinutes(90)), Ciclo(oggi07.AddMinutes(181)));

        var righe = (await PaginaAsync(s)).Righe;

        Assert.Equal(6, righe.Count);
        Assert.IsType<ScanRunEntry>(righe[0]);
        var bucoBreve = Assert.IsType<ScanGapEntry>(righe[1]);
        Assert.Equal((oggi07.AddMinutes(90), oggi07.AddMinutes(181)), (bucoBreve.Dal, bucoBreve.Al));
        Assert.IsType<ScanRunEntry>(righe[2]);
        Assert.IsType<ScanRunEntry>(righe[3]);
        var notte = Assert.IsType<ScanGapEntry>(righe[4]);
        Assert.Equal("Nessuna scansione dalle 20:00 alle 07:00", notte.Describe(Scenario.OraFerma));
        Assert.IsType<ScanRunEntry>(righe[5]);
    }

    [Fact]
    public async Task Un_buco_di_piu_giorni_mostra_le_date()
    {
        await using var s = await Scenario.CreateAsync();
        await CicliAsync(s, Ciclo(new DateTime(2026, 12, 5, 19, 0, 0, DateTimeKind.Utc)), Ciclo(new DateTime(2026, 12, 10, 6, 0, 0, DateTimeKind.Utc)));

        var buco = Assert.Single((await PaginaAsync(s)).Righe.OfType<ScanGapEntry>());

        Assert.Equal("Nessuna scansione dal 05/12/2026 20:00 al 10/12/2026 07:00", buco.Describe(Scenario.OraFerma));
    }

    [Fact]
    public async Task Il_buco_tra_due_pagine_compare_in_fondo_alla_prima()
    {
        await using var s = await Scenario.CreateAsync();
        var cicli = Enumerable.Range(0, 51).Select(h => Ciclo(Scenario.Adesso.UtcDateTime.AddHours(-h))).ToList();
        cicli[^1].Inizio = cicli[^1].Inizio.AddHours(-10);
        await CicliAsync(s, [.. cicli]);

        var prima = (await PaginaAsync(s)).Righe;

        Assert.IsType<ScanGapEntry>(prima[^1]);
        Assert.Equal(50, prima.OfType<ScanRunEntry>().Count());
    }
}
