using System.Net;
using IpMonitor.Core.Data;
using IpMonitor.Core.Settings;
using IpMonitor.Core.Users;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Tests;

public class ImpostazioniTests
{
    private static List<KeyValuePair<string, string>> Valori(string intervallo = "60", string tentativi = "2", string dns = "") =>
    [
        new("IntervalMinutes", intervallo),
        new("Parallelism", "64"),
        new("TimeoutMs", "1000"),
        new("Attempts", tentativi),
        new("DnsServer", dns),
        new("RetentionDays", "180"),
        new("MetricsWindowDays", "30"),
    ];

    private static async Task<ScanSettings> SalvateAsync(IpMonitorFactory app)
    {
        await using var db = app.CreateContext();
        return await new SettingsService(db).LoadAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Mostra_valori_intervalli_ammessi_e_predefiniti()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var html = (await browser.GetAsync("/impostazioni")).Html;

        Assert.Contains("name=\"IntervalMinutes\" type=\"number\" min=\"5\" max=\"1440\" value=\"60\"", html, StringComparison.Ordinal);
        Assert.Contains("da 5 a 1440, predefinito 60", html, StringComparison.Ordinal);
        Assert.Contains("da 1 a 5, predefinito 2", html, StringComparison.Ordinal);
        Assert.Contains("name=\"DnsServer\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Salva_le_impostazioni()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var salvataggio = await browser.PostAsync("/impostazioni", Valori(intervallo: "30", dns: "10.100.0.10"));

        Assert.Equal(HttpStatusCode.Redirect, salvataggio.Stato);
        var html = (await browser.GetAsync("/impostazioni")).Html;
        Assert.Contains("Impostazioni salvate", html, StringComparison.Ordinal);
        Assert.Contains("value=\"30\"", html, StringComparison.Ordinal);
        Assert.Equal((30, "10.100.0.10"), ((await SalvateAsync(app)).IntervalMinutes, (await SalvateAsync(app)).DnsServer));
    }

    [Fact]
    public async Task Un_server_dns_vuoto_usa_quello_di_sistema()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        await browser.PostAsync("/impostazioni", Valori(dns: "10.100.0.10"));

        await browser.PostAsync("/impostazioni", Valori(dns: "  "));

        Assert.Null((await SalvateAsync(app)).DnsServer);
    }

    [Fact]
    public async Task Con_un_valore_errato_non_salva_nulla_e_conserva_quelli_inseriti()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var pagina = await browser.PostAsync("/impostazioni", Valori(intervallo: "30", tentativi: "9"));

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("<span class=\"campo-errore\" id=\"errore-Attempts\">Il numero di tentativi deve essere tra 1 e 5: 9 non è ammesso.</span>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"30\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"9\"", pagina.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("Impostazioni salvate", pagina.Html, StringComparison.Ordinal);
        Assert.Equal(60, (await SalvateAsync(app)).IntervalMinutes);
    }

    [Fact]
    public async Task Un_valore_non_numerico_e_un_errore_del_campo()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var pagina = await browser.PostAsync("/impostazioni", Valori(intervallo: "un'ora"));

        Assert.Contains("id=\"errore-IntervalMinutes\">Scrivi un numero intero.</span>", pagina.Html, StringComparison.Ordinal);
        Assert.Equal(60, (await SalvateAsync(app)).IntervalMinutes);
    }
}
