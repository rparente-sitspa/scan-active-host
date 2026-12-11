using System.Globalization;
using System.Net;
using IpMonitor.Core.Data;
using IpMonitor.Core.Users;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Tests;

/// <summary>Home con i riquadri delle reti e scelta delle reti (spec home).</summary>
public class HomeTests
{
    private static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

    [Fact]
    public async Task Il_riquadro_mostra_usati_liberi_e_la_barra()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        await using (var db = app.CreateContext())
        {
            var adesso = app.Time.GetUtcNow().UtcDateTime;
            for (var i = 1; i <= 54; i++)
            {
                db.IpAddresses.Add(new IpAddress { NetworkId = uffici, Indirizzo = $"10.100.2.{i}", IndirizzoNum = 0x0A640200 + i, UltimoVisto = adesso });
            }

            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);
        var pagina = await browser.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains($"href=\"/ip?rete={uffici}\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("10.100.2.0/24", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("<meter min=\"0\" max=\"254\" value=\"54\">21%</meter>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("<strong>54</strong> usati", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("<strong>200</strong> liberi", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("Ultima scansione: nessuna scansione eseguita", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("href=\"/home/reti\"", pagina.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Il_riquadro_porta_all_elenco_ip_filtrato_per_la_rete()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        var produzione = await Dati.ReteAsync(app, "Produzione", "10.100.5.0/24");
        await Dati.IpAsync(app, uffici, "10.100.2.15", 0);
        await Dati.IpAsync(app, produzione, "10.100.5.1", 0);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        Assert.Contains($"href=\"/ip?rete={uffici}\"", (await browser.GetAsync("/")).Html, StringComparison.Ordinal);
        var elenco = (await browser.GetAsync($"/ip?rete={uffici}")).Html;

        Assert.Contains($"<option value=\"{uffici}\" selected=\"selected\">Uffici</option>", elenco, StringComparison.Ordinal);
        Assert.Contains("10.100.2.15", elenco, StringComparison.Ordinal);
        Assert.DoesNotContain("10.100.5.1", elenco, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Senza_reti_l_amministratore_trova_il_collegamento_nuova_rete()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var admin = await Utenti.BrowserConAsync(app, Roles.Amministratore, "admin2");
        using var lettore = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var perAdmin = (await admin.GetAsync("/")).Html;
        var perLettore = (await lettore.GetAsync("/")).Html;

        Assert.Contains("Nessuna rete configurata", perAdmin, StringComparison.Ordinal);
        Assert.Contains("href=\"/impostazioni/reti/nuova\"", perAdmin, StringComparison.Ordinal);
        Assert.Contains("Nessuna rete configurata", perLettore, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/impostazioni/reti/nuova\"", perLettore, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Il_lettore_sceglie_le_reti_della_sua_home()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        var produzione = await Dati.ReteAsync(app, "Produzione", "10.100.5.0/24");
        var server = await Dati.ReteAsync(app, "Server", "10.100.9.0/24");
        using var lettore = await Utenti.BrowserConAsync(app, Roles.Lettore);
        using var altro = await Utenti.BrowserConAsync(app, Roles.Lettore, "anna");

        var modulo = await lettore.GetAsync("/home/reti");
        Assert.Equal(HttpStatusCode.OK, modulo.Stato);
        Assert.Contains($"name=\"Reti\" value=\"{produzione}\"", modulo.Html, StringComparison.Ordinal);

        var salvataggio = await lettore.PostAsync("/home/reti", [new("Reti", Id(uffici)), new("Reti", Id(server))]);

        Assert.Equal(HttpStatusCode.Redirect, salvataggio.Stato);
        Assert.Equal("/", salvataggio.Destinazione);
        var home = (await lettore.GetAsync("/")).Html;
        Assert.Contains("Reti della home salvate", home, StringComparison.Ordinal);
        Assert.Contains($"href=\"/ip?rete={uffici}\"", home, StringComparison.Ordinal);
        Assert.Contains($"href=\"/ip?rete={server}\"", home, StringComparison.Ordinal);
        Assert.DoesNotContain($"href=\"/ip?rete={produzione}\"", home, StringComparison.Ordinal);
        Assert.Contains($"href=\"/ip?rete={produzione}\"", (await altro.GetAsync("/")).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Piu_di_nove_reti_sono_rifiutate()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var reti = new List<int>();
        for (var i = 1; i <= 10; i++)
        {
            reti.Add(await Dati.ReteAsync(app, $"Rete {i:00}", $"10.100.{i}.0/24"));
        }

        using var lettore = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await lettore.PostAsync("/home/reti", reti.Select(r => new KeyValuePair<string, string>("Reti", Id(r))));

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("Puoi scegliere al massimo 9 reti", pagina.Html, StringComparison.Ordinal);
        Assert.Contains($"name=\"Reti\" value=\"{reti[9]}\" checked", pagina.Html, StringComparison.Ordinal);
        await using var db = app.CreateContext();
        Assert.False(await db.UserHomeNetworks.AnyAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Una_rete_scelta_e_disattivata_compare_come_non_attiva()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var magazzino = await Dati.ReteAsync(app, "Magazzino", "10.100.7.0/24", attiva: false);
        using var lettore = await Utenti.BrowserConAsync(app, Roles.Lettore);

        await lettore.PostAsync("/home/reti", [new("Reti", Id(magazzino))]);
        var home = (await lettore.GetAsync("/")).Html;

        Assert.Contains($"href=\"/ip?rete={magazzino}\"", home, StringComparison.Ordinal);
        Assert.Contains("non attiva", home, StringComparison.Ordinal);
    }
}
