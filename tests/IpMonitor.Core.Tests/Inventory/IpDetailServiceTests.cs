using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;

namespace IpMonitor.Core.Tests.Inventory;

public class IpDetailServiceTests
{
    private static async Task<IpDetail?> DettaglioAsync(Scenario s, int ipId)
    {
        await using var db = s.Database.CreateContext();
        return await s.Dettaglio(db).LoadAsync(ipId, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task I_dati_principali_coincidono_con_la_riga_dell_elenco()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var id = await s.IpAsync(uffici, "10.100.2.15", 1, "pc-015.sit.local", "00-11-22-33-44-55", Scenario.Presenza(18, 16), IpState.InUso);

        var dettaglio = await DettaglioAsync(s, id);

        Assert.NotNull(dettaglio);
        Assert.Equal(Assert.Single((await s.CaricaAsync()).Rows), dettaglio.Riga);
        Assert.Equal(Scenario.Adesso.UtcDateTime.AddDays(-101), dettaglio.PrimoVisto);
        Assert.Equal(Scenario.Adesso.UtcDateTime.AddDays(-1), dettaglio.MacVistoIl);
        Assert.Equal(1.5, dettaglio.UltimoRttMs);
        Assert.Equal(IpState.InUso, dettaglio.Stato.Stato);
        Assert.Equal(30, dettaglio.WindowDays);
    }

    [Fact]
    public async Task Il_dettaglio_usa_la_finestra_della_rete_dell_ip()
    {
        await using var s = await Scenario.CreateAsync();
        var server = await s.ReteAsync("Server", "10.100.9.0/24", finestraGiorni: 7);
        var id = await s.IpAsync(server, "10.100.9.1", 0, presenza: Scenario.Presenza(30));

        var dettaglio = await DettaglioAsync(s, id);

        Assert.NotNull(dettaglio);
        Assert.Equal(7, dettaglio.WindowDays);
        Assert.Equal((7, 7), (dettaglio.Riga.GiorniPresenza, dettaglio.Riga.GiorniScansionati));
    }

    [Fact]
    public async Task Un_ip_inesistente_non_ha_dettaglio()
    {
        await using var s = await Scenario.CreateAsync();

        Assert.Null(await DettaglioAsync(s, 999));
    }

    [Fact]
    public async Task Il_calendario_usa_la_presenza_dell_ip_e_il_fuso_del_server()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var id = await s.IpAsync(uffici, "10.100.2.1", 0, presenza: [(0, 24, 8), (1, 24, 0)]);
        await s.IpAsync(uffici, "10.100.2.2", 0, presenza: [(2, 24, 24)]);

        var giorni = (await DettaglioAsync(s, id))!.Calendario.Giorni;

        Assert.Equal(Scenario.Oggi, giorni[^1].Data);
        Assert.Equal(
            [PresenceKind.NonScansionato, PresenceKind.Assente, PresenceKind.Presente],
            giorni.TakeLast(3).Select(g => g.Tipo));
    }

    [Fact]
    public async Task Lo_storico_dei_nomi_parte_dal_piu_recente()
    {
        await using var s = await Scenario.CreateAsync();
        var id = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.1", 0, "pc-new.sit.local");
        var cambio = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        await using (var db = s.Database.CreateContext())
        {
            db.HostnameHistory.AddRange(
                new HostnameHistory { IpId = id, Hostname = "pc-old.sit.local", VistoDal = cambio.AddMonths(-6), VistoFinoAl = cambio },
                new HostnameHistory { IpId = id, Hostname = "pc-new.sit.local", VistoDal = cambio });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var nomi = (await DettaglioAsync(s, id))!.Nomi;

        Assert.Equal(["pc-new.sit.local", "pc-old.sit.local"], nomi.Select(n => n.Nome));
        Assert.True(nomi[0].AncoraInUso);
        Assert.Equal(cambio, nomi[1].VistoFinoAl);
    }

    [Fact]
    public async Task Mostra_gli_ultimi_48_cicli_in_cui_l_ip_e_stato_scansionato()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var id = await s.IpAsync(uffici, "10.100.2.1", 0);
        var altro = await s.IpAsync(uffici, "10.100.2.2", 0);
        await using (var db = s.Database.CreateContext())
        {
            for (var ora = 100; ora >= 1; ora--)
            {
                var ciclo = new ScanRun { Inizio = Scenario.Adesso.UtcDateTime.AddHours(-ora), Esito = ScanOutcome.Ok };
                db.ScanRuns.Add(ciclo);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);

                // Le ultime 10 ore l'IP non è stato scansionato: contano solo i cicli in cui c'era.
                if (ora > 10)
                {
                    db.PingSamples.Add(new PingSample { ScanRunId = ciclo.Id, IpId = id, Riuscito = ora % 2 == 0, RttMs = ora % 2 == 0 ? ora : null });
                }

                db.PingSamples.Add(new PingSample { ScanRunId = ciclo.Id, IpId = altro, Riuscito = true, RttMs = 1 });
            }

            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var risposte = (await DettaglioAsync(s, id))!.UltimeRisposte;

        Assert.Equal(48, risposte.Count);
        Assert.Equal(Scenario.Adesso.UtcDateTime.AddHours(-11), risposte[0].Ciclo);
        Assert.Equal(Scenario.Adesso.UtcDateTime.AddHours(-58), risposte[^1].Ciclo);
        Assert.Equal((false, (double?)null), (risposte[0].Riuscito, risposte[0].RttMs));
        Assert.Equal((true, (double?)12), (risposte[1].Riuscito, risposte[1].RttMs));
    }

    [Fact]
    public async Task Senza_campioni_le_risposte_sono_vuote_ma_il_resto_resta()
    {
        await using var s = await Scenario.CreateAsync();
        var id = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.1", 170, "pc.sit.local", presenza: [(170, 24, 24)]);
        await using (var db = s.Database.CreateContext())
        {
            db.HostnameHistory.Add(new HostnameHistory { IpId = id, Hostname = "pc.sit.local", VistoDal = Scenario.Adesso.UtcDateTime.AddDays(-300) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var dettaglio = (await DettaglioAsync(s, id))!;

        Assert.Empty(dettaglio.UltimeRisposte);
        Assert.Single(dettaglio.Nomi);
        Assert.Contains(dettaglio.Calendario.Giorni, g => g.Tipo == PresenceKind.Presente);
    }
}
