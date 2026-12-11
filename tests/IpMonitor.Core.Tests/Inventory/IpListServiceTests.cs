using IpMonitor.Core.Data;

namespace IpMonitor.Core.Tests.Inventory;

public class IpListServiceTests
{
    [Fact]
    public async Task Una_riga_per_ip_con_tutte_le_colonne()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var presenza = Enumerable.Range(0, 30).Select(g => (g, 24, g < 18 ? 16 : 0)).ToList();
        var id = await s.IpAsync(uffici, "10.100.2.15", 1, "pc-015.sit.local", "00-11-22-33-44-55", presenza, IpState.InUso);

        var risultato = await s.CaricaAsync();

        var riga = Assert.Single(risultato.Rows);
        Assert.Equal(30, risultato.WindowDays);
        Assert.Equal(30, riga.WindowDays);
        Assert.Equal(1, risultato.Total);
        Assert.Equal(id, riga.Id);
        Assert.Equal(("10.100.2.15", "Uffici", "pc-015.sit.local", "00-11-22-33-44-55"), (riga.Indirizzo, riga.Rete, riga.Nome, riga.Mac));
        Assert.Equal(Scenario.Adesso.UtcDateTime.AddDays(-1), riga.UltimoVisto);
        Assert.Equal(1, riga.GiorniFa);
        Assert.Equal((18, 30), (riga.GiorniPresenza, riga.GiorniScansionati));
        Assert.Equal(100.0 * 18 * 16 / 720, riga.Tasso);
        Assert.Equal(IpState.InUso, riga.Stato);
    }

    [Fact]
    public async Task Ogni_ip_usa_la_finestra_delle_metriche_della_sua_rete()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var server = await s.ReteAsync("Server", "10.100.9.0/24", finestraGiorni: 7);
        await s.IpAsync(uffici, "10.100.2.15", 0, presenza: Scenario.Presenza(7));
        await s.IpAsync(server, "10.100.9.1", 0, presenza: Scenario.Presenza(7));

        var risultato = await s.CaricaAsync();

        var pc = risultato.Rows.Single(r => r.Indirizzo == "10.100.2.15");
        var srv = risultato.Rows.Single(r => r.Indirizzo == "10.100.9.1");
        Assert.Equal((30, 7, 30), (pc.WindowDays, pc.GiorniPresenza, pc.GiorniScansionati));
        Assert.Equal((7, 7, 7, 100.0), (srv.WindowDays, srv.GiorniPresenza, srv.GiorniScansionati, srv.Tasso));
        Assert.Null(risultato.WindowDays);
    }

    [Fact]
    public async Task La_finestra_dell_elenco_e_quella_delle_reti_filtrate()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var server = await s.ReteAsync("Server", "10.100.9.0/24", finestraGiorni: 7);
        await s.IpAsync(uffici, "10.100.2.15", 0);

        Assert.Equal(7, (await s.CaricaAsync($"rete={server}")).WindowDays);
        Assert.Equal(30, (await s.CaricaAsync($"rete={uffici}")).WindowDays);
        Assert.Null((await s.CaricaAsync($"rete={uffici}&rete={server}")).WindowDays);
    }

    [Fact]
    public async Task Il_filtro_di_presenza_usa_la_finestra_della_rete()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var server = await s.ReteAsync("Server", "10.100.9.0/24", finestraGiorni: 7);
        await s.IpAsync(uffici, "10.100.2.15", 0, presenza: Scenario.Presenza(10));
        await s.IpAsync(server, "10.100.9.1", 0, presenza: Scenario.Presenza(10));

        Assert.Equal(["10.100.9.1"], await s.IndirizziAsync("presenza_sotto=8"));
    }

    [Fact]
    public async Task Il_nome_impostato_prevale_sul_nome_dns()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(uffici, "10.100.2.15", 0, "pc-015.sit.local", nomeImpostato: "PC Rossi contabilità");
        await s.IpAsync(uffici, "10.100.2.16", 0, "pc-016.sit.local");
        await s.IpAsync(uffici, "10.100.2.17", 0, stato: IpState.InUso);

        var righe = (await s.CaricaAsync()).Rows;

        Assert.Equal(
            [("PC Rossi contabilità", "pc-015.sit.local"), ("pc-016.sit.local", "pc-016.sit.local"), ((string?)null, (string?)null)],
            righe.Select(r => (r.Nome, r.NomeDns)));
    }

    [Fact]
    public async Task La_ricerca_trova_sia_il_nome_impostato_sia_il_nome_dns()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(uffici, "10.100.2.15", 0, "pc-015.sit.local", nomeImpostato: "PC Rossi");
        await s.IpAsync(uffici, "10.100.2.16", 0, "pc-016.sit.local");

        Assert.Equal(["10.100.2.15"], await s.IndirizziAsync("q=pc-015"));
        Assert.Equal(["10.100.2.15"], await s.IndirizziAsync("q=rossi"));
    }

    [Fact]
    public async Task Senza_nome_e_nome_duplicato_usano_il_nome_mostrato()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(uffici, "10.100.2.1", 0, nomeImpostato: "Stampante");
        await s.IpAsync(uffici, "10.100.2.2", 0, "stampante");
        await s.IpAsync(uffici, "10.100.2.3", 0, "pc-003.sit.local", nomeImpostato: "PC Rossi");
        await s.IpAsync(uffici, "10.100.2.4", 0, "pc-003.sit.local");
        await s.IpAsync(uffici, "10.100.2.5", 0);

        Assert.Equal(["10.100.2.5"], await s.IndirizziAsync("senza_nome=1"));
        Assert.Equal(["10.100.2.1", "10.100.2.2"], await s.IndirizziAsync("nome_duplicato=1"));
    }

    [Fact]
    public async Task L_ordinamento_per_nome_usa_il_nome_mostrato()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(uffici, "10.100.2.1", 0, "zz.sit.local", nomeImpostato: "Archivio");
        await s.IpAsync(uffici, "10.100.2.2", 0, "mm.sit.local");

        Assert.Equal(["10.100.2.1", "10.100.2.2"], await s.IndirizziAsync("ordina=nome"));
    }

    [Fact]
    public async Task Un_ip_mai_visto_e_mai_scansionato_non_ha_valori_inventati()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(uffici, "10.100.2.200", null);

        var riga = Assert.Single((await s.CaricaAsync()).Rows);

        Assert.Null(riga.UltimoVisto);
        Assert.Null(riga.GiorniFa);
        Assert.Null(riga.Tasso);
        Assert.Equal((0, 0), (riga.GiorniPresenza, riga.GiorniScansionati));
        Assert.Null(riga.Stato);
    }

    [Fact]
    public async Task Gli_ip_delle_reti_disattivate_restano_nell_elenco()
    {
        await using var s = await Scenario.CreateAsync();
        var vecchia = await s.ReteAsync("Vecchia", "10.100.9.0/24", attiva: false);
        await s.IpAsync(vecchia, "10.100.9.1", 300);

        var riga = Assert.Single((await s.CaricaAsync()).Rows);

        Assert.Equal("Vecchia", riga.Rete);
        Assert.False(riga.ReteAttiva);
    }

    [Fact]
    public async Task Filtra_per_una_o_piu_reti()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var produzione = await s.ReteAsync("Produzione", "10.100.5.0/24");
        var ospiti = await s.ReteAsync("Ospiti", "10.100.7.0/24");
        await s.IpAsync(uffici, "10.100.2.1", 0);
        await s.IpAsync(produzione, "10.100.5.1", 0);
        await s.IpAsync(ospiti, "10.100.7.1", 0);

        Assert.Equal(["10.100.2.1", "10.100.5.1"], await s.IndirizziAsync($"rete={uffici}&rete={produzione}"));
        Assert.Equal(["10.100.7.1"], await s.IndirizziAsync($"rete={ospiti}"));
    }

    [Fact]
    public async Task Filtra_per_ultimo_collegamento_con_le_soglie_esatte()
    {
        await using var s = await Scenario.CreateAsync();
        var rete = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(rete, "10.100.2.1", 0);
        await s.IpAsync(rete, "10.100.2.2", 7);
        await s.IpAsync(rete, "10.100.2.3", 8);
        await s.IpAsync(rete, "10.100.2.4", 10);
        await s.IpAsync(rete, "10.100.2.5", 90);
        await s.IpAsync(rete, "10.100.2.6", 120);
        await s.IpAsync(rete, "10.100.2.7", null);

        Assert.Equal(["10.100.2.6"], await s.IndirizziAsync("visto=oltre&giorni=90"));
        Assert.Equal(["10.100.2.1", "10.100.2.2"], await s.IndirizziAsync("visto=entro&giorni=7"));
        Assert.Equal(["10.100.2.7"], await s.IndirizziAsync("visto=mai"));
    }

    [Fact]
    public async Task I_giorni_fa_usano_il_fuso_del_server()
    {
        await using var s = await Scenario.CreateAsync();
        var rete = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await using (var db = s.Database.CreateContext())
        {
            // 09/12 23:30 UTC sono già le 00:30 del 10/12 nel fuso del server: oggi, non ieri.
            db.IpAddresses.Add(new IpAddress { NetworkId = rete, Indirizzo = "10.100.2.1", IndirizzoNum = 1, UltimoVisto = new DateTime(2026, 12, 9, 23, 30, 0, DateTimeKind.Utc) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(0, Assert.Single((await s.CaricaAsync()).Rows).GiorniFa);
    }

    [Fact]
    public async Task Filtra_per_giorni_di_presenza_inferiori_a_n()
    {
        await using var s = await Scenario.CreateAsync();
        var rete = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(rete, "10.100.2.1", 40, presenza: Scenario.Presenza(0));
        await s.IpAsync(rete, "10.100.2.2", 0, presenza: Scenario.Presenza(2));
        await s.IpAsync(rete, "10.100.2.3", 0, presenza: Scenario.Presenza(20));

        Assert.Equal(["10.100.2.1", "10.100.2.2"], await s.IndirizziAsync("presenza_sotto=3"));
    }

    [Fact]
    public async Task Cerca_in_indirizzo_nome_e_mac()
    {
        await using var s = await Scenario.CreateAsync();
        var rete = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(rete, "10.100.2.1", 0, "stampante-2p.sit.local");
        await s.IpAsync(rete, "10.100.2.15", 0, "pc-015.sit.local", "00-11-22-33-44-55");
        await s.IpAsync(rete, "10.100.2.30", 0, "server.sit.local", "AA-BB-CC-00-11-22");

        Assert.Equal(["10.100.2.1"], await s.IndirizziAsync("q=STAMP"));
        Assert.Equal(["10.100.2.15"], await s.IndirizziAsync("q=00%3A11%3A22%3A33"));
        Assert.Equal(["10.100.2.15", "10.100.2.30"], await s.IndirizziAsync("q=001122"));
        Assert.Equal(["10.100.2.1", "10.100.2.15"], await s.IndirizziAsync("q=10.100.2.1"));
    }

    [Fact]
    public async Task Filtra_gli_ip_senza_nome_e_quelli_con_un_nome_duplicato()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var produzione = await s.ReteAsync("Produzione", "10.100.3.0/24");
        await s.IpAsync(uffici, "10.100.2.20", 50, "pc-vecchio.sit.local");
        await s.IpAsync(produzione, "10.100.3.40", 0, "PC-VECCHIO.sit.local");
        await s.IpAsync(uffici, "10.100.2.21", 0, "unico.sit.local");
        await s.IpAsync(uffici, "10.100.2.22", 0);

        Assert.Equal(["10.100.2.20", "10.100.3.40"], await s.IndirizziAsync("nome_duplicato=1"));
        Assert.Equal(["10.100.2.22"], await s.IndirizziAsync("senza_nome=1"));
        Assert.Equal(["10.100.2.20"], await s.IndirizziAsync($"rete={uffici}&nome_duplicato=1"));
    }

    [Fact]
    public async Task Filtra_per_stato_compreso_nessuno_stato()
    {
        await using var s = await Scenario.CreateAsync();
        var rete = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(rete, "10.100.2.1", 0, stato: IpState.DaEliminare);
        await s.IpAsync(rete, "10.100.2.2", 0, stato: IpState.InUso);
        await s.IpAsync(rete, "10.100.2.3", 0);

        Assert.Equal(["10.100.2.1"], await s.IndirizziAsync("stato=da_eliminare"));
        Assert.Equal(["10.100.2.1", "10.100.2.3"], await s.IndirizziAsync("stato=da_eliminare&stato=nessuno"));
    }

    [Fact]
    public async Task I_filtri_si_combinano()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var produzione = await s.ReteAsync("Produzione", "10.100.5.0/24");
        await s.IpAsync(uffici, "10.100.2.1", 40, "pc-1.sit.local");
        await s.IpAsync(uffici, "10.100.2.2", 1, "pc-2.sit.local");
        await s.IpAsync(uffici, "10.100.2.3", 40);
        await s.IpAsync(produzione, "10.100.5.1", 40, "pc-3.sit.local");

        Assert.Equal(["10.100.2.1"], await s.IndirizziAsync($"rete={uffici}&visto=oltre&giorni=30&q=pc"));
        Assert.Equal(4, (await s.CaricaAsync($"rete={uffici}&visto=oltre&giorni=30&q=pc")).Total);
    }

    [Fact]
    public async Task Gli_indirizzi_sono_ordinati_come_numeri()
    {
        await using var s = await Scenario.CreateAsync();
        var rete = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(rete, "10.100.2.10", 0);
        await s.IpAsync(rete, "10.100.2.9", 0);
        await s.IpAsync(rete, "10.100.2.100", 0);

        Assert.Equal(["10.100.2.9", "10.100.2.10", "10.100.2.100"], await s.IndirizziAsync(string.Empty));
        Assert.Equal(["10.100.2.100", "10.100.2.10", "10.100.2.9"], await s.IndirizziAsync("ordina=indirizzo&verso=desc"));
    }

    [Fact]
    public async Task In_ordine_decrescente_di_giorni_fa_i_mai_visti_vengono_per_primi()
    {
        await using var s = await Scenario.CreateAsync();
        var rete = await s.ReteAsync("Uffici", "10.100.2.0/24");
        await s.IpAsync(rete, "10.100.2.1", 5);
        await s.IpAsync(rete, "10.100.2.2", null);
        await s.IpAsync(rete, "10.100.2.3", 90);

        Assert.Equal(["10.100.2.2", "10.100.2.3", "10.100.2.1"], await s.IndirizziAsync("ordina=giorni_fa&verso=desc"));
        Assert.Equal(["10.100.2.1", "10.100.2.3", "10.100.2.2"], await s.IndirizziAsync("ordina=giorni_fa"));
    }

    [Theory]
    [InlineData("rete", "10.100.5.1")]
    [InlineData("nome", "10.100.2.2")]
    [InlineData("mac", "10.100.2.2")]
    [InlineData("presenza", "10.100.5.1")]
    [InlineData("tasso", "10.100.5.1")]
    [InlineData("stato", "10.100.5.1")]
    public async Task Ogni_colonna_e_ordinabile(string colonna, string primo)
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var produzione = await s.ReteAsync("Produzione", "10.100.5.0/24");
        await s.IpAsync(uffici, "10.100.2.1", 0, "zeta.sit.local", "FF-00-00-00-00-01", Scenario.Presenza(20), IpState.InUso);
        await s.IpAsync(uffici, "10.100.2.2", 0, "alfa.sit.local", "00-00-00-00-00-02", Scenario.Presenza(10), IpState.Liberato);
        await s.IpAsync(produzione, "10.100.5.1", 30, null, null, Scenario.Presenza(0));

        Assert.Equal(primo, (await s.IndirizziAsync($"ordina={colonna}"))[0]);
    }
}
