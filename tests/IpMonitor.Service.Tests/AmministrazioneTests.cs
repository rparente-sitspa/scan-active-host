using System.Net;
using IpMonitor.Core.Data;
using IpMonitor.Core.Settings;
using IpMonitor.Core.Users;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Tests;

public class RetiTests
{
    [Fact]
    public async Task Elenca_le_reti_con_il_numero_di_ip()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        await Dati.ReteAsync(app, "Vecchia", "10.100.9.0/24", attiva: false);
        await Dati.IpAsync(app, uffici, "10.100.2.1", 0);
        await Dati.IpAsync(app, uffici, "10.100.2.2", null);
        await using (var db = app.CreateContext())
        {
            var rete = await db.Networks.SingleAsync(n => n.Id == uffici, TestContext.Current.CancellationToken);
            rete.Descrizione = "Piano terra";
            rete.CollegataAlServer = true;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        var html = (await browser.GetAsync("/reti")).Html;

        Assert.Equal(["Uffici", "10.100.2.0/24", "Piano terra", "sì", "sì", "2"], Celle.DellaRiga(html, "Uffici").Take(6));
        Assert.Equal(["Vecchia", "10.100.9.0/24", "", "no", "no", "0"], Celle.DellaRiga(html, "Vecchia").Take(6));
    }

    [Fact]
    public async Task Aggiunge_una_rete_normalizzando_il_cidr()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var salvataggio = await browser.PostAsync("/reti", [new("Nome", "Produzione"), new("Cidr", "10.100.5.77/24"), new("Descrizione", "")], "/reti?handler=salva");

        Assert.Equal(HttpStatusCode.Redirect, salvataggio.Stato);
        Assert.Equal("/reti", salvataggio.Destinazione);
        var html = (await browser.GetAsync("/reti")).Html;
        Assert.Contains("Rete Produzione aggiunta", html, StringComparison.Ordinal);
        Assert.Equal(["Produzione", "10.100.5.0/24", "", "sì", "no", "0"], Celle.DellaRiga(html, "Produzione").Take(6));
    }

    [Fact]
    public async Task Una_rete_sovrapposta_mostra_l_errore_accanto_al_campo_e_conserva_i_valori()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var pagina = await browser.PostAsync("/reti", [new("Nome", "Nuova"), new("Cidr", "10.100.2.128/25"), new("Descrizione", "secondo piano")], "/reti?handler=salva");

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("<span class=\"campo-errore\" id=\"errore-Cidr\">La rete 10.100.2.128/25 si sovrappone alla rete Uffici (10.100.2.0/24).</span>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"Nuova\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"10.100.2.128/25\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"secondo piano\"", pagina.Html, StringComparison.Ordinal);
        await using var db = app.CreateContext();
        Assert.Equal(1, await db.Networks.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Modifica_una_rete()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var modulo = await browser.GetAsync($"/reti?modifica={uffici}");
        Assert.Contains("value=\"Uffici\"", modulo.Html, StringComparison.Ordinal);

        var salvataggio = await browser.PostAsync(
            $"/reti?modifica={uffici}",
            [new("Id", uffici.ToString(System.Globalization.CultureInfo.InvariantCulture)), new("Nome", "Uffici sede"), new("Cidr", "10.100.2.0/23"), new("Descrizione", "")],
            "/reti?handler=salva");

        Assert.Equal(HttpStatusCode.Redirect, salvataggio.Stato);
        await using var db = app.CreateContext();
        var rete = await db.Networks.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(("Uffici sede", "10.100.2.0/23"), (rete.Nome, rete.Cidr));
    }

    [Fact]
    public async Task Disattiva_e_riattiva_una_rete_senza_perdere_gli_ip()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var produzione = await Dati.ReteAsync(app, "Produzione", "10.100.5.0/24");
        await Dati.IpAsync(app, produzione, "10.100.5.1", 0);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        var id = produzione.ToString(System.Globalization.CultureInfo.InvariantCulture);

        var disattiva = await browser.PostAsync("/reti", [new("Id", id), new("Attiva", "false")], "/reti?handler=attiva");

        Assert.Equal(HttpStatusCode.Redirect, disattiva.Stato);
        var html = (await browser.GetAsync("/reti")).Html;
        Assert.Contains("Rete Produzione disattivata", html, StringComparison.Ordinal);
        Assert.Equal("no", Celle.DellaRiga(html, "Produzione")[3]);
        Assert.Contains("10.100.5.1", (await browser.GetAsync("/ip")).Html, StringComparison.Ordinal);

        await browser.PostAsync("/reti", [new("Id", id), new("Attiva", "true")], "/reti?handler=attiva");
        Assert.Equal("sì", Celle.DellaRiga((await browser.GetAsync("/reti")).Html, "Produzione")[3]);
    }
}

public class ScansioniTests
{
    [Fact]
    public async Task Lo_storico_mostra_i_cicli_e_il_buco()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await using (var db = app.CreateContext())
        {
            // A Roma: 20:00 di ieri, 07:00 di oggi e un ciclo in corso dalle 07:45.
            db.ScanRuns.AddRange(
                new ScanRun { Inizio = new DateTime(2026, 12, 9, 19, 0, 0, DateTimeKind.Utc), Fine = new DateTime(2026, 12, 9, 19, 2, 5, DateTimeKind.Utc), Esito = ScanOutcome.Ok, IpControllati = 254, IpAttivi = 41 },
                new ScanRun { Inizio = new DateTime(2026, 12, 10, 6, 0, 0, DateTimeKind.Utc), Fine = new DateTime(2026, 12, 10, 6, 1, 0, DateTimeKind.Utc), Esito = ScanOutcome.Errore },
                new ScanRun { Inizio = new DateTime(2026, 12, 10, 6, 45, 0, DateTimeKind.Utc) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        var html = (await browser.GetAsync("/scansioni")).Html;

        Assert.Equal(["09/12/2026 20:00", "09/12/2026 20:02", "2 min 5 s", "ok", "254", "41"], Celle.DellaRiga(html, "09/12/2026 20:00"));
        Assert.Equal(["10/12/2026 07:45", "", "", "in corso", "0", "0"], Celle.DellaRiga(html, "10/12/2026 07:45"));
        Assert.Contains("Nessuna scansione dalle 20:00 alle 07:00", html, StringComparison.Ordinal);
        Assert.True(
            html.IndexOf("10/12/2026 07:00", StringComparison.Ordinal) < html.IndexOf("Nessuna scansione", StringComparison.Ordinal)
            && html.IndexOf("Nessuna scansione", StringComparison.Ordinal) < html.IndexOf("09/12/2026 20:00", StringComparison.Ordinal),
            "Il buco sta tra i due cicli");
    }

    [Fact]
    public async Task Scansiona_ora_avvia_una_scansione()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var avvio = await browser.PostAsync("/scansioni", [], "/scansioni?handler=scansiona");

        Assert.Equal(HttpStatusCode.Redirect, avvio.Stato);
        Assert.Equal(1, app.Scansione.Richieste);
        Assert.Contains("Scansione avviata", (await browser.GetAsync("/scansioni")).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scansiona_ora_con_un_ciclo_in_corso_non_ne_avvia_un_altro()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        app.Scansione.IsRunning = true;
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        await browser.PostAsync("/scansioni", [], "/scansioni?handler=scansiona");

        Assert.Equal(0, app.Scansione.Richieste);
        Assert.Contains("Una scansione è già in corso", (await browser.GetAsync("/scansioni")).Html, StringComparison.Ordinal);
    }
}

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
