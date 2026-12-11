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
    public async Task Elenca_tutte_le_reti_in_ordine_di_nome_con_usati_e_liberi()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.ReteAsync("Vecchia", "10.100.9.0/24", attiva: false);
        await s.IpAsync(uffici, "10.100.2.1", 2);
        await s.IpAsync(uffici, "10.100.2.2", null);

        var riepilogo = await RiepilogoAsync(s);

        Assert.Equal(["Uffici", "Vecchia"], riepilogo.Reti.Select(r => r.Nome));
        var riga = riepilogo.Reti[0];
        Assert.Equal(("10.100.2.0/24", true), (riga.Cidr, riga.Attiva));
        Assert.Equal((1, 253), (riga.Uso.Usati, riga.Uso.Liberi));
        Assert.False(riepilogo.Reti[1].Attiva);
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

    [Theory]
    [InlineData(30, false)]
    [InlineData(31, true)]
    public async Task La_soglia_usa_l_intervallo_piu_breve_tra_le_reti_attive(int minutiFa, bool ferma)
    {
        await using var s = await Scenario.CreateAsync();
        await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.ReteAsync("Server", "10.100.9.0/24", parametri: new NetworkParameters { IntervalMinutes = 15 });
        await s.ReteAsync("Spenta", "10.100.7.0/24", attiva: false, parametri: new NetworkParameters { IntervalMinutes = 5 });
        await ScansioneAsync(s, TimeSpan.FromMinutes(minutiFa), ScanOutcome.Ok);

        Assert.Equal(ferma, (await RiepilogoAsync(s)).UltimaScansione.Ferma);
    }
}
