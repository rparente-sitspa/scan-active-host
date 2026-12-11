using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;
using IpMonitor.Core.Settings;

namespace IpMonitor.Core.Tests.Inventory;

public class SummaryServiceTests
{
    private static async Task<Summary> RiepilogoAsync(Scenario s)
    {
        await using var db = s.Database.CreateContext();
        return await new SummaryService(db, s.Elenco(db), new SettingsService(db), s.Time).LoadAsync(TestContext.Current.CancellationToken);
    }

    private static async Task ScansioneAsync(Scenario s, TimeSpan iniziataFa, ScanOutcome? esito)
    {
        await using var db = s.Database.CreateContext();
        var inizio = Scenario.Adesso.UtcDateTime - iniziataFa;
        db.ScanRuns.Add(new ScanRun { Inizio = inizio, Fine = esito is null ? null : inizio.AddMinutes(2), Esito = esito });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Conta_gli_ip_di_ogni_rete_per_eta()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.ReteAsync("Vuota", "10.100.8.0/24");
        await s.IpAsync(uffici, "10.100.2.1", 2);
        await s.IpAsync(uffici, "10.100.2.2", 10);
        await s.IpAsync(uffici, "10.100.2.3", 40);
        await s.IpAsync(uffici, "10.100.2.4", 100);
        await s.IpAsync(uffici, "10.100.2.5", null);

        var riepilogo = await RiepilogoAsync(s);

        Assert.Equal(["Uffici", "Vuota"], riepilogo.Reti.Select(r => r.Nome));
        var riga = riepilogo.Reti[0];
        Assert.Equal(("10.100.2.0/24", true), (riga.Cidr, riga.Attiva));
        Assert.Equal(5, riga[SummaryCount.Totali]);
        Assert.Equal(1, riga[SummaryCount.Attivi7Giorni]);
        Assert.Equal(2, riga[SummaryCount.NonVistiDaOltre30]);
        Assert.Equal(1, riga[SummaryCount.NonVistiDaOltre90]);
        Assert.Equal(1, riga[SummaryCount.MaiVisti]);
        Assert.All(SummaryService.Counts, c => Assert.Equal(0, riepilogo.Reti[1][c]));
    }

    [Fact]
    public async Task Un_ip_visto_esattamente_7_giorni_fa_e_attivo()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(uffici, "10.100.2.1", 7);

        Assert.Equal(1, (await RiepilogoAsync(s)).Reti[0][SummaryCount.Attivi7Giorni]);
    }

    [Fact]
    public async Task Una_rete_disattivata_compare_con_i_suoi_conteggi()
    {
        await using var s = await Scenario.CreateAsync();
        var vecchia = await s.ReteAsync("Vecchia", "10.100.9.0/24", attiva: false);
        await s.IpAsync(vecchia, "10.100.9.1", 200);

        var riga = Assert.Single((await RiepilogoAsync(s)).Reti);

        Assert.False(riga.Attiva);
        Assert.Equal(1, riga[SummaryCount.NonVistiDaOltre90]);
    }

    [Fact]
    public async Task Ogni_conteggio_coincide_con_le_righe_dell_elenco_filtrato()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var produzione = await s.ReteAsync("Produzione", "10.100.5.0/24");
        foreach (var (giorni, n) in new int?[] { 0, 7, 8, 30, 31, 90, 91, null }.Select((g, n) => (g, n)))
        {
            await s.IpAsync(uffici, $"10.100.2.{n + 1}", giorni);
            await s.IpAsync(produzione, $"10.100.5.{n + 1}", giorni);
        }

        foreach (var rete in (await RiepilogoAsync(s)).Reti)
        {
            foreach (var conteggio in SummaryService.Counts)
            {
                var filtro = SummaryService.FilterFor(rete.Id, conteggio);
                Assert.Equal(rete[conteggio], (await s.CaricaAsync(filtro.ToQuery())).Rows.Count);
            }
        }
    }

    [Fact]
    public async Task Senza_cicli_indica_che_non_ci_sono_scansioni()
    {
        await using var s = await Scenario.CreateAsync();

        var ultima = (await RiepilogoAsync(s)).UltimaScansione;

        Assert.Null(ultima.Inizio);
        Assert.Equal("nessuna scansione eseguita", ultima.Describe(Scenario.OraFerma));
        Assert.False(ultima.Ferma);
    }

    [Fact]
    public async Task Mostra_l_ultimo_ciclo_con_il_suo_esito()
    {
        await using var s = await Scenario.CreateAsync();
        await ScansioneAsync(s, TimeSpan.FromDays(1), ScanOutcome.Errore);
        await ScansioneAsync(s, TimeSpan.FromMinutes(30), ScanOutcome.Ok);

        var ultima = (await RiepilogoAsync(s)).UltimaScansione;

        // 11:30 UTC sono le 12:30 nel fuso +1 dello scenario.
        Assert.Equal("oggi 12:30, ok", ultima.Describe(Scenario.OraFerma));
        Assert.False(ultima.Ferma);
    }

    [Fact]
    public async Task Un_ciclo_di_ieri_mostra_la_data()
    {
        await using var s = await Scenario.CreateAsync();
        await ScansioneAsync(s, TimeSpan.FromHours(20), ScanOutcome.Interrotto);

        Assert.Equal("09/12/2026 17:00, interrotto", (await RiepilogoAsync(s)).UltimaScansione.Describe(Scenario.OraFerma));
    }

    [Fact]
    public async Task Un_ciclo_senza_esito_e_in_corso()
    {
        await using var s = await Scenario.CreateAsync();
        await ScansioneAsync(s, TimeSpan.FromMinutes(5), null);

        var ultima = (await RiepilogoAsync(s)).UltimaScansione;

        Assert.True(ultima.InCorso);
        Assert.Equal("in corso, iniziata oggi 12:55", ultima.Describe(Scenario.OraFerma));
    }

    [Theory]
    [InlineData(120, false)]
    [InlineData(121, true)]
    [InlineData(180, true)]
    public async Task Le_scansioni_sembrano_ferme_oltre_il_doppio_dell_intervallo(int minutiFa, bool ferma)
    {
        await using var s = await Scenario.CreateAsync();
        await ScansioneAsync(s, TimeSpan.FromMinutes(minutiFa), ScanOutcome.Ok);

        Assert.Equal(ferma, (await RiepilogoAsync(s)).UltimaScansione.Ferma);
    }
}
