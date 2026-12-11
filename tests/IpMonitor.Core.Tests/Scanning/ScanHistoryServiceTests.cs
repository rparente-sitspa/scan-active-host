using IpMonitor.Core.Data;
using IpMonitor.Core.Scanning;
using IpMonitor.Core.Settings;
using IpMonitor.Core.Tests.Inventory;
using Microsoft.Extensions.Logging.Abstractions;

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
        return await Servizio(s, db).LoadAsync(pagina, TestContext.Current.CancellationToken);
    }

    internal static ScanHistoryService Servizio(Scenario s, IpMonitorDbContext db, IScanControl? scansioni = null) =>
        new(db, new SettingsService(db), scansioni ?? new FakeScanControl(), s.Time, Scenario.Fuso, NullLogger<ScanHistoryService>.Instance);

    private static async Task<ScanRunDetail?> DettaglioAsync(Scenario s, int ciclo)
    {
        await using var db = s.Database.CreateContext();
        return await Servizio(s, db).LoadDetailAsync(ciclo, TestContext.Current.CancellationToken);
    }

    /// <summary>Un ciclo concluso con le reti registrate e i campioni indicati.</summary>
    private static async Task<int> CicloConCampioniAsync(Scenario s, DateTime inizio, int[] reti, params (int IpId, bool Riuscito, double? Rtt)[] campioni)
    {
        await using var db = s.Database.CreateContext();
        var ciclo = Ciclo(inizio);
        db.ScanRuns.Add(ciclo);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.ScanRunNetworks.AddRange(reti.Select(r => new ScanRunNetwork { ScanRunId = ciclo.Id, NetworkId = r }));
        db.PingSamples.AddRange(campioni.Select(c => new PingSample { ScanRunId = ciclo.Id, IpId = c.IpId, Riuscito = c.Riuscito, RttMs = c.Rtt }));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return ciclo.Id;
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
    public async Task Il_buco_usa_l_intervallo_piu_breve_tra_le_reti_attive()
    {
        await using var s = await Scenario.CreateAsync();
        await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.ReteAsync("Server", "10.100.9.0/24", parametri: new NetworkParameters { IntervalMinutes = 15 });
        await s.ReteAsync("Spenta", "10.100.7.0/24", attiva: false, parametri: new NetworkParameters { IntervalMinutes = 5 });
        // Intervallo 15 minuti, soglia 22,5: c'è un buco solo tra il secondo e il terzo ciclo.
        var inizio = new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc);
        await CicliAsync(s, Ciclo(inizio), Ciclo(inizio.AddMinutes(20)), Ciclo(inizio.AddMinutes(45)));

        var righe = (await PaginaAsync(s)).Righe;

        Assert.Equal(4, righe.Count);
        var buco = Assert.IsType<ScanGapEntry>(righe[1]);
        Assert.Equal((inizio.AddMinutes(20), inizio.AddMinutes(45)), (buco.Dal, buco.Al));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task La_scadenza_usa_la_conservazione_piu_breve_tra_le_reti_del_ciclo(bool conOspiti, bool scaduto)
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24", parametri: new NetworkParameters { RetentionDays = 180 });
        var ospiti = await s.ReteAsync("Ospiti", "10.100.5.0/24", parametri: new NetworkParameters { RetentionDays = 90 });
        await s.ReteAsync("Breve", "10.100.6.0/24", parametri: new NetworkParameters { RetentionDays = 30 });
        var id = await CicloConCampioniAsync(s, Scenario.Adesso.UtcDateTime.AddDays(-100), conOspiti ? [uffici, ospiti] : [uffici]);

        var dettaglio = Assert.IsType<ScanRunDetail>(await DettaglioAsync(s, id));

        Assert.Equal(scaduto, dettaglio.CampioniScaduti);
        Assert.Equal(!scaduto, dettaglio.Eliminabile);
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

    // --- Reti dei cicli e dettaglio (spec amministrazione)

    [Fact]
    public async Task Lo_storico_mostra_le_reti_registrate_oppure_ricavate_dai_campioni()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.0.0.0/28");
        var server = await s.ReteAsync("Server", "10.0.1.0/30");
        var ip = await s.IpAsync(uffici, "10.0.0.1", 0);
        var adesso = Scenario.Adesso.UtcDateTime;
        var registrato = await CicloConCampioniAsync(s, adesso, [uffici, server]);
        var ricavato = await CicloConCampioniAsync(s, adesso.AddHours(-1), [], (ip, true, 1));
        var senzaDati = await CicloConCampioniAsync(s, adesso.AddHours(-2), []);

        var cicli = (await PaginaAsync(s)).Righe.OfType<ScanRunEntry>().ToDictionary(c => c.Id);

        Assert.Equal(["Server", "Uffici"], cicli[registrato].Reti);
        Assert.Equal(["Uffici"], cicli[ricavato].Reti);
        Assert.Empty(cicli[senzaDati].Reti);
    }

    [Fact]
    public async Task Il_dettaglio_mostra_le_reti_e_gli_ip_in_ordine_di_indirizzo()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.0.0.0/28");
        var server = await s.ReteAsync("Server", "10.0.1.0/30");
        var tre = await s.IpAsync(uffici, "10.0.0.3", 0);
        var uno = await s.IpAsync(uffici, "10.0.0.1", null);
        var dieci = await s.IpAsync(uffici, "10.0.0.10", 0);
        var srv = await s.IpAsync(server, "10.0.1.1", 0);
        var id = await CicloConCampioniAsync(
            s, Scenario.Adesso.UtcDateTime.AddDays(-1), [uffici, server], (tre, true, 2.5), (uno, false, null), (dieci, true, 4), (srv, true, 1));

        var dettaglio = Assert.IsType<ScanRunDetail>(await DettaglioAsync(s, id));

        Assert.Equal(["Server", "Uffici"], dettaglio.Ciclo.Reti);
        Assert.Equal(
            [("Server", 1, 1), ("Uffici", 3, 2)],
            dettaglio.Reti.Select(r => (r.Nome, r.Controllati, r.Risposte)));
        Assert.Equal(
            [("10.0.0.1", false, null), ("10.0.0.3", true, 2.5), ("10.0.0.10", true, 4), ("10.0.1.1", true, 1)],
            dettaglio.Ip.Select(i => (i.Indirizzo, i.Riuscito, i.RttMs)));
        Assert.Equal("Uffici", dettaglio.Ip[0].Rete);
        Assert.False(dettaglio.CampioniScaduti);
        Assert.True(dettaglio.Eliminabile);
    }

    [Fact]
    public async Task Una_rete_registrata_senza_campioni_compare_con_zero_controllati()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.0.0.0/28");
        var id = await CicloConCampioniAsync(s, Scenario.Adesso.UtcDateTime, [uffici]);

        var rete = Assert.Single(Assert.IsType<ScanRunDetail>(await DettaglioAsync(s, id)).Reti);

        Assert.Equal(("Uffici", 0, 0), (rete.Nome, rete.Controllati, rete.Risposte));
    }

    [Fact]
    public async Task Il_dettaglio_di_un_ciclo_oltre_la_conservazione_dice_che_i_campioni_sono_scaduti()
    {
        await using var s = await Scenario.CreateAsync();
        var id = await CicloConCampioniAsync(s, Scenario.Adesso.UtcDateTime.AddDays(-200), []);

        var dettaglio = Assert.IsType<ScanRunDetail>(await DettaglioAsync(s, id));

        Assert.True(dettaglio.CampioniScaduti);
        Assert.False(dettaglio.Eliminabile);
        Assert.Empty(dettaglio.Ip);
        Assert.Equal((254, 40), (dettaglio.Ciclo.IpControllati, dettaglio.Ciclo.IpAttivi));
    }

    [Fact]
    public async Task Un_ciclo_in_corso_non_si_puo_eliminare()
    {
        await using var s = await Scenario.CreateAsync();
        await CicliAsync(s, new ScanRun { Inizio = Scenario.Adesso.UtcDateTime });
        var id = Assert.IsType<ScanRunEntry>(Assert.Single((await PaginaAsync(s)).Righe)).Id;

        Assert.False(Assert.IsType<ScanRunDetail>(await DettaglioAsync(s, id)).Eliminabile);
    }

    [Fact]
    public async Task Il_dettaglio_di_un_ciclo_inesistente_e_null()
    {
        await using var s = await Scenario.CreateAsync();

        Assert.Null(await DettaglioAsync(s, 42));
    }
}
