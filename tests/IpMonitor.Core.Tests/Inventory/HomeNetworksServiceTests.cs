using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Tests.Inventory;

/// <summary>Reti della home di ogni utente (spec home).</summary>
public class HomeNetworksServiceTests
{
    private static async Task<int> UtenteAsync(Scenario s, string nome)
    {
        await using var db = s.Database.CreateContext();
        var user = new User
        {
            Utente = nome,
            UtenteNormalizzato = nome,
            HashPassword = "x",
            Ruolo = "lettore",
            SecurityStamp = nome,
            CreatoIl = Scenario.Adesso.UtcDateTime,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return user.Id;
    }

    /// <summary>Reti "Rete 01" ... "Rete NN", attive, create in ordine inverso per provare l'ordinamento.</summary>
    private static async Task<List<int>> RetiAsync(Scenario s, int quante)
    {
        var ids = new List<int>();
        for (var i = quante; i >= 1; i--)
        {
            ids.Add(await s.ReteAsync($"Rete {i:00}", $"10.100.{i}.0/24"));
        }

        ids.Reverse();
        return ids;
    }

    private static async Task<IReadOnlyList<int>> HomeAsync(Scenario s, int utente)
    {
        await using var db = s.Database.CreateContext();
        return await new HomeNetworksService(db).HomeNetworkIdsAsync(utente, TestContext.Current.CancellationToken);
    }

    private static async Task SalvaAsync(Scenario s, int utente, IEnumerable<int> reti)
    {
        await using var db = s.Database.CreateContext();
        await new HomeNetworksService(db).SaveAsync(utente, reti, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Senza_scelta_mostra_le_prime_9_reti_attive_per_nome()
    {
        await using var s = await Scenario.CreateAsync();
        var reti = await RetiAsync(s, 12);
        await s.ReteAsync("Rete 00 spenta", "10.200.0.0/24", attiva: false);
        var mario = await UtenteAsync(s, "mario");

        Assert.Equal(reti.Take(9), await HomeAsync(s, mario));
        await using var db = s.Database.CreateContext();
        Assert.False(await new HomeNetworksService(db).HasChoiceAsync(mario, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task La_scelta_vale_solo_per_l_utente()
    {
        await using var s = await Scenario.CreateAsync();
        var reti = await RetiAsync(s, 12);
        var mario = await UtenteAsync(s, "mario");
        var anna = await UtenteAsync(s, "anna");

        await SalvaAsync(s, mario, [reti[11], reti[0], reti[5]]);

        Assert.Equal([reti[0], reti[5], reti[11]], await HomeAsync(s, mario));
        Assert.Equal(reti.Take(9), await HomeAsync(s, anna));
        await using var db = s.Database.CreateContext();
        Assert.True(await new HomeNetworksService(db).HasChoiceAsync(mario, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Piu_di_9_reti_sono_rifiutate_senza_modifiche()
    {
        await using var s = await Scenario.CreateAsync();
        var reti = await RetiAsync(s, 12);
        var mario = await UtenteAsync(s, "mario");
        await SalvaAsync(s, mario, [reti[0]]);

        var errore = await Assert.ThrowsAsync<HomeNetworksValidationException>(() => SalvaAsync(s, mario, reti.Take(10)));

        Assert.Equal("Puoi scegliere al massimo 9 reti: ne hai scelte 10.", errore.Message);
        Assert.Equal([reti[0]], await HomeAsync(s, mario));
    }

    [Fact]
    public async Task Una_scelta_vuota_torna_alle_reti_predefinite()
    {
        await using var s = await Scenario.CreateAsync();
        var reti = await RetiAsync(s, 3);
        var mario = await UtenteAsync(s, "mario");
        await SalvaAsync(s, mario, [reti[1]]);

        await SalvaAsync(s, mario, []);

        Assert.Equal(reti, await HomeAsync(s, mario));
    }

    [Fact]
    public async Task Una_rete_nuova_non_entra_nella_scelta()
    {
        await using var s = await Scenario.CreateAsync();
        var reti = await RetiAsync(s, 3);
        var mario = await UtenteAsync(s, "mario");
        await SalvaAsync(s, mario, [reti[0], reti[2]]);

        await s.ReteAsync("Laboratorio", "10.150.0.0/24");

        Assert.Equal([reti[0], reti[2]], await HomeAsync(s, mario));
    }

    [Fact]
    public async Task Una_rete_scelta_e_poi_disattivata_resta_nella_home()
    {
        await using var s = await Scenario.CreateAsync();
        var reti = await RetiAsync(s, 3);
        var mario = await UtenteAsync(s, "mario");
        await SalvaAsync(s, mario, [reti[1]]);

        await using (var db = s.Database.CreateContext())
        {
            await db.Networks.Where(n => n.Id == reti[1]).ExecuteUpdateAsync(n => n.SetProperty(r => r.Attiva, false), TestContext.Current.CancellationToken);
        }

        Assert.Equal([reti[1]], await HomeAsync(s, mario));
    }

    [Fact]
    public async Task Reti_inesistenti_e_ripetute_sono_ignorate()
    {
        await using var s = await Scenario.CreateAsync();
        var reti = await RetiAsync(s, 2);
        var mario = await UtenteAsync(s, "mario");

        await SalvaAsync(s, mario, [reti[0], reti[0], 999]);

        Assert.Equal([reti[0]], await HomeAsync(s, mario));
    }
}
