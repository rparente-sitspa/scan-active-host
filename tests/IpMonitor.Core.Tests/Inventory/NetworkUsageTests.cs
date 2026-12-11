using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;
using IpMonitor.Core.Settings;

namespace IpMonitor.Core.Tests.Inventory;

/// <summary>IP usati e liberi per rete (spec riepilogo-reti, IP usati e liberi).</summary>
public class NetworkUsageTests
{
    private static async Task<NetworkSummary> ReteAsync(Scenario s, string nome)
    {
        await using var db = s.Database.CreateContext();
        var riepilogo = await new SummaryService(db, s.Elenco(db), new SettingsService(db), s.Time).LoadAsync(TestContext.Current.CancellationToken);
        return riepilogo.Reti.Single(r => r.Nome == nome);
    }

    [Fact]
    public async Task Usato_se_visto_negli_ultimi_180_giorni()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(uffici, "10.100.2.1", 2);
        await s.IpAsync(uffici, "10.100.2.2", 180);
        await s.IpAsync(uffici, "10.100.2.3", 181);
        await s.IpAsync(uffici, "10.100.2.4", null);

        var uso = (await ReteAsync(s, "Uffici")).Uso;

        Assert.Equal((2, 252, 254), (uso.Usati, uso.Liberi, uso.Indirizzi));
        Assert.Equal(1, uso.Percentuale);
    }

    [Fact]
    public async Task Lo_stato_manuale_ha_la_precedenza()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(uffici, "10.100.2.1", null, stato: IpState.InUso);
        await s.IpAsync(uffici, "10.100.2.2", 1, stato: IpState.Liberato);
        await s.IpAsync(uffici, "10.100.2.3", 1, stato: IpState.DaEliminare);
        await s.IpAsync(uffici, "10.100.2.4", 300, stato: IpState.DaVerificare);

        var uso = (await ReteAsync(s, "Uffici")).Uso;

        Assert.Equal((2, 252), (uso.Usati, uso.Liberi));
    }

    [Fact]
    public async Task Una_rete_non_ancora_scansionata_e_tutta_libera()
    {
        await using var s = await Scenario.CreateAsync();
        await s.ReteAsync("Produzione", "10.100.5.0/24");

        var uso = (await ReteAsync(s, "Produzione")).Uso;

        Assert.Equal((0, 254, 254), (uso.Usati, uso.Liberi, uso.Indirizzi));
        Assert.Equal(0, uso.Percentuale);
    }

    [Fact]
    public async Task Gli_ip_fuori_dal_cidr_attuale_non_contano()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/25");
        await s.IpAsync(uffici, "10.100.2.10", 1);
        await s.IpAsync(uffici, "10.100.2.127", 1); // ora è il broadcast della /25
        await s.IpAsync(uffici, "10.100.2.200", 1);

        var uso = (await ReteAsync(s, "Uffici")).Uso;

        Assert.Equal((1, 125, 126), (uso.Usati, uso.Liberi, uso.Indirizzi));
    }

    [Theory]
    [InlineData("10.100.9.0/31", 2)]
    [InlineData("10.100.9.7/32", 1)]
    public async Task Reti_31_e_32_contano_tutti_gli_indirizzi(string cidr, int indirizzi)
    {
        await using var s = await Scenario.CreateAsync();
        var piccola = await s.ReteAsync("Piccola", cidr);
        await s.IpAsync(piccola, cidr.Split('/')[0], 0);

        var uso = (await ReteAsync(s, "Piccola")).Uso;

        Assert.Equal((1, indirizzi - 1, indirizzi), (uso.Usati, uso.Liberi, uso.Indirizzi));
    }

    [Fact]
    public async Task La_percentuale_e_arrotondata_all_intero()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        for (var i = 1; i <= 54; i++)
        {
            await s.IpAsync(uffici, $"10.100.2.{i}", 0);
        }

        var uso = (await ReteAsync(s, "Uffici")).Uso;

        Assert.Equal((54, 200, 21), (uso.Usati, uso.Liberi, uso.Percentuale));
    }

    [Fact]
    public async Task Il_riepilogo_porta_descrizione_e_collegamento_al_server()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await using (var db = s.Database.CreateContext())
        {
            var rete = await db.Networks.FindAsync([uffici], TestContext.Current.CancellationToken);
            rete!.Descrizione = "Piano terra";
            rete.CollegataAlServer = true;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var riga = await ReteAsync(s, "Uffici");

        Assert.Equal(("Piano terra", true), (riga.Descrizione, riga.CollegataAlServer));
    }
}
