using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;
using IpMonitor.Core.Networking;
using Microsoft.Data.Sqlite;

namespace IpMonitor.Core.Tests.Inventory;

public class IpStatusServiceTests
{
    private static async Task<IpStatusInfo> LeggiAsync(Scenario s, int ipId)
    {
        await using var db = s.Database.CreateContext();
        return await new IpStatusService(db, s.Time).GetAsync(ipId, TestContext.Current.CancellationToken);
    }

    private static async Task<IpStatusSaveResult> SalvaAsync(Scenario s, int ipId, IpState? stato, string? nota, string utente)
    {
        await using var db = s.Database.CreateContext();
        return await new IpStatusService(db, s.Time).SaveAsync(ipId, stato, nota, utente, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Un_ip_mai_valutato_non_ha_stato()
    {
        await using var s = await Scenario.CreateAsync();
        var ip = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.1", 0);

        Assert.Equal(IpStatusInfo.None, await LeggiAsync(s, ip));
    }

    [Fact]
    public async Task Salva_stato_e_nota_con_autore_e_data()
    {
        await using var s = await Scenario.CreateAsync();
        var ip = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.1", 0);

        Assert.Equal(IpStatusSaveResult.Salvato, await SalvaAsync(s, ip, IpState.DaEliminare, "  PC dismesso a novembre  ", "mrossi"));

        Assert.Equal(
            new IpStatusInfo(IpState.DaEliminare, "PC dismesso a novembre", "mrossi", Scenario.Adesso.UtcDateTime),
            await LeggiAsync(s, ip));
    }

    [Fact]
    public async Task Lo_stato_si_salva_con_il_codice_in_italiano()
    {
        await using var s = await Scenario.CreateAsync();
        var ip = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.1", 0);
        await SalvaAsync(s, ip, IpState.InUso, null, "mrossi");

        await using var connessione = new SqliteConnection(s.Database.ConnectionString);
        await connessione.OpenAsync(TestContext.Current.CancellationToken);
        await using var comando = connessione.CreateCommand();
        comando.CommandText = "SELECT stato FROM ip_status";

        Assert.Equal("in_uso", await comando.ExecuteScalarAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Un_salvataggio_senza_modifiche_non_cambia_autore_e_data()
    {
        await using var s = await Scenario.CreateAsync();
        var ip = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.1", 0);
        await SalvaAsync(s, ip, IpState.InUso, "Stampante del 2° piano", "lbianchi");
        s.Time.Advance(TimeSpan.FromDays(3));

        // Il browser manda gli a capo come CRLF e può aggiungere spazi: non sono modifiche.
        Assert.Equal(IpStatusSaveResult.NessunaModifica, await SalvaAsync(s, ip, IpState.InUso, "Stampante del 2° piano ", "mrossi"));

        var stato = await LeggiAsync(s, ip);
        Assert.Equal(("lbianchi", Scenario.Adesso.UtcDateTime), (stato.ModificatoDa, stato.ModificatoIl));
    }

    [Fact]
    public async Task Gli_a_capo_della_nota_sono_normalizzati()
    {
        await using var s = await Scenario.CreateAsync();
        var ip = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.1", 0);
        await SalvaAsync(s, ip, null, "riga 1\r\nriga 2", "mrossi");
        s.Time.Advance(TimeSpan.FromHours(1));

        Assert.Equal(IpStatusSaveResult.NessunaModifica, await SalvaAsync(s, ip, null, "riga 1\nriga 2", "lbianchi"));
        Assert.Equal("riga 1\nriga 2", (await LeggiAsync(s, ip)).Nota);
    }

    [Fact]
    public async Task Una_nota_troppo_lunga_viene_rifiutata_e_lo_stato_resta()
    {
        await using var s = await Scenario.CreateAsync();
        var ip = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.1", 0);
        await SalvaAsync(s, ip, IpState.InUso, "breve", "lbianchi");

        Assert.Equal(IpStatusSaveResult.Salvato, await SalvaAsync(s, ip, IpState.InUso, new string('x', 1000), "mrossi"));
        var errore = await Assert.ThrowsAsync<IpStatusValidationException>(() => SalvaAsync(s, ip, IpState.Liberato, new string('x', 1001), "mrossi"));

        Assert.Equal("La nota può avere al massimo 1.000 caratteri: ne ha 1.001.", errore.Message);
        Assert.Equal(IpState.InUso, (await LeggiAsync(s, ip)).Stato);
    }

    private static async Task<IpStatusSaveResult> SalvaConNomeAsync(Scenario s, int ipId, IpState? stato, string? nome, string? nota, string utente)
    {
        await using var db = s.Database.CreateContext();
        return await new IpStatusService(db, s.Time).SaveAsync(ipId, stato, nome, nota, utente, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Salva_il_nome_impostato_con_autore_e_data()
    {
        await using var s = await Scenario.CreateAsync();
        var ip = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.15", 0, "pc-015.sit.local");

        Assert.Equal(IpStatusSaveResult.Salvato, await SalvaConNomeAsync(s, ip, null, "  PC Rossi contabilità ", null, "mrossi"));

        Assert.Equal(
            new IpStatusInfo(null, null, "mrossi", Scenario.Adesso.UtcDateTime) { Nome = "PC Rossi contabilità" },
            await LeggiAsync(s, ip));
    }

    [Fact]
    public async Task Cambiare_solo_il_nome_aggiorna_autore_e_data()
    {
        await using var s = await Scenario.CreateAsync();
        var ip = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.15", 0);
        await SalvaConNomeAsync(s, ip, IpState.InUso, "PC Rossi", "nota", "lbianchi");
        s.Time.Advance(TimeSpan.FromDays(1));

        Assert.Equal(IpStatusSaveResult.NessunaModifica, await SalvaConNomeAsync(s, ip, IpState.InUso, "PC Rossi ", "nota", "mrossi"));
        Assert.Equal(IpStatusSaveResult.Salvato, await SalvaConNomeAsync(s, ip, IpState.InUso, "PC Bianchi", "nota", "mrossi"));

        var stato = await LeggiAsync(s, ip);
        Assert.Equal(("PC Bianchi", "mrossi", Scenario.Adesso.UtcDateTime.AddDays(1)), (stato.Nome, stato.ModificatoDa, stato.ModificatoIl));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Un_nome_vuoto_torna_al_nome_dns(string? vuoto)
    {
        await using var s = await Scenario.CreateAsync();
        var ip = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.15", 0);
        await SalvaConNomeAsync(s, ip, null, "PC Rossi", null, "mrossi");

        Assert.Equal(IpStatusSaveResult.Salvato, await SalvaConNomeAsync(s, ip, null, vuoto, null, "mrossi"));

        Assert.Null((await LeggiAsync(s, ip)).Nome);
    }

    [Fact]
    public async Task Il_salvataggio_senza_nome_conserva_il_nome_impostato()
    {
        await using var s = await Scenario.CreateAsync();
        var ip = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.15", 0);
        await SalvaConNomeAsync(s, ip, null, "PC Rossi", null, "mrossi");

        await SalvaAsync(s, ip, IpState.InUso, null, "mrossi");

        Assert.Equal("PC Rossi", (await LeggiAsync(s, ip)).Nome);
    }

    [Fact]
    public async Task Un_nome_troppo_lungo_viene_rifiutato_e_non_cambia_nulla()
    {
        await using var s = await Scenario.CreateAsync();
        var ip = await s.IpAsync(await s.ReteAsync("Uffici", "10.100.2.0/24"), "10.100.2.15", 0);
        await SalvaConNomeAsync(s, ip, IpState.InUso, "PC Rossi", "breve", "lbianchi");

        Assert.Equal(IpStatusSaveResult.Salvato, await SalvaConNomeAsync(s, ip, IpState.InUso, new string('x', 255), "breve", "mrossi"));
        var errore = await Assert.ThrowsAsync<IpStatusValidationException>(
            () => SalvaConNomeAsync(s, ip, IpState.Liberato, new string('y', 256), "altra", "mrossi"));

        Assert.Equal("Il nome può avere al massimo 255 caratteri: ne ha 256.", errore.Message);
        var stato = await LeggiAsync(s, ip);
        Assert.Equal((IpState.InUso, new string('x', 255), "breve"), (stato.Stato, stato.Nome, stato.Nota));
    }

    [Fact]
    public async Task Un_ip_inesistente_non_si_puo_modificare()
    {
        await using var s = await Scenario.CreateAsync();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => SalvaAsync(s, 999, IpState.InUso, null, "mrossi"));
    }

    [Fact]
    public async Task Lo_stato_resta_se_la_rete_viene_disattivata_o_l_ip_cambia_rete()
    {
        await using var s = await Scenario.CreateAsync();
        var uffici = await s.ReteAsync("Uffici", "10.100.2.0/24");
        var altra = await s.ReteAsync("Altra", "10.100.0.0/16");
        var ip = await s.IpAsync(uffici, "10.100.2.1", 0);
        await SalvaAsync(s, ip, IpState.Liberato, null, "mrossi");

        await using (var db = s.Database.CreateContext())
        {
            await new NetworkService(db, s.Time).SetActiveAsync(uffici, false, TestContext.Current.CancellationToken);
            (await db.IpAddresses.FindAsync([ip], TestContext.Current.CancellationToken))!.NetworkId = altra;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(IpState.Liberato, (await LeggiAsync(s, ip)).Stato);
    }
}
