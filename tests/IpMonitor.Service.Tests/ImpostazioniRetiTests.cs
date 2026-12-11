using System.Globalization;
using System.Net;
using IpMonitor.Core.Settings;
using IpMonitor.Core.Users;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Tests;

/// <summary>Reti nelle Impostazioni: elenco con i parametri propri, nuova rete, modifica, attivazione (spec amministrazione).</summary>
public class ImpostazioniRetiTests
{
    private static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

    /// <summary>Nome, CIDR, descrizione e i sette parametri del modulo; i parametri non indicati restano vuoti.</summary>
    private static List<KeyValuePair<string, string>> Modulo(string nome, string cidr, string descrizione = "", params (string Campo, string Valore)[] parametri)
    {
        var campi = new List<KeyValuePair<string, string>> { new("Nome", nome), new("Cidr", cidr), new("Descrizione", descrizione) };
        foreach (var campo in new[] { "IntervalMinutes", "Parallelism", "TimeoutMs", "Attempts", "DnsServer", "RetentionDays", "MetricsWindowDays" })
        {
            campi.Add(new(campo, parametri.FirstOrDefault(p => p.Campo == campo).Valore ?? string.Empty));
        }

        return campi;
    }

    private static async Task<NetworkParameters> ParametriAsync(IpMonitorFactory app, int rete)
    {
        await using var db = app.CreateContext();
        return NetworkParameters.Of(await db.Networks.SingleAsync(n => n.Id == rete, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Impostazioni_elenca_tutte_le_reti_con_i_parametri_propri()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        var magazzino = await Dati.ReteAsync(app, "Magazzino", "10.100.7.0/24", attiva: false);
        await using (var db = app.CreateContext())
        {
            var rete = await db.Networks.SingleAsync(n => n.Id == uffici, TestContext.Current.CancellationToken);
            (rete.Descrizione, rete.CollegataAlServer, rete.IntervalloMinuti, rete.ServerDns) = ("Piano terra", true, 15, "10.100.9.10");
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        var html = (await browser.GetAsync("/impostazioni")).Html;

        Assert.Equal(["Uffici", "10.100.2.0/24", "Piano terra", "sì", "sì", "intervallo 15 minuti, server DNS 10.100.9.10"], Celle.DellaRiga(html, "Uffici")[..6]);
        Assert.Equal(["Magazzino", "10.100.7.0/24", "", "no", "no", "predefiniti"], Celle.DellaRiga(html, "Magazzino")[..6]);
        Assert.Contains($"href=\"/impostazioni/reti/{uffici}\"", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"/impostazioni/reti/{magazzino}\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/impostazioni/reti/nuova\"", html, StringComparison.Ordinal);
        Assert.Contains("Riattiva", Celle.DellaRiga(html, "Magazzino")[6], StringComparison.Ordinal);
        Assert.Contains("Disattiva", Celle.DellaRiga(html, "Uffici")[6], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nuova_rete_senza_parametri_torna_alle_impostazioni_con_il_cidr_normalizzato()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var salvataggio = await browser.PostAsync("/impostazioni/reti/nuova", Modulo("Produzione", "10.100.5.77/24"));

        Assert.Equal(HttpStatusCode.Redirect, salvataggio.Stato);
        Assert.Equal("/impostazioni", salvataggio.Destinazione);
        await using var db = app.CreateContext();
        var rete = await db.Networks.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(("10.100.5.0/24", true), (rete.Cidr, rete.Attiva));
        Assert.False(NetworkParameters.Of(rete).HasAny);
        var impostazioni = (await browser.GetAsync("/impostazioni")).Html;
        Assert.Contains("Rete Produzione aggiunta", impostazioni, StringComparison.Ordinal);
        Assert.Equal("predefiniti", Celle.DellaRiga(impostazioni, "Produzione")[5]);
    }

    [Fact]
    public async Task Nuova_rete_con_parametri_propri()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var salvataggio = await browser.PostAsync(
            "/impostazioni/reti/nuova",
            Modulo("Server", "10.100.9.0/24", "", ("IntervalMinutes", "15"), ("Attempts", "4"), ("DnsServer", "10.100.9.10"), ("MetricsWindowDays", "7")));

        Assert.Equal(HttpStatusCode.Redirect, salvataggio.Stato);
        await using var db = app.CreateContext();
        var rete = await db.Networks.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            new NetworkParameters { IntervalMinutes = 15, Attempts = 4, DnsServer = "10.100.9.10", MetricsWindowDays = 7 },
            NetworkParameters.Of(rete));
    }

    [Fact]
    public async Task Il_modulo_mostra_il_predefinito_accanto_a_ogni_parametro()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await using (var db = app.CreateContext())
        {
            await new SettingsService(db).SaveAsync(new ScanSettings { IntervalMinutes = 30, DnsServer = "10.100.0.10" }, TestContext.Current.CancellationToken);
        }

        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        var html = (await browser.GetAsync("/impostazioni/reti/nuova")).Html;

        Assert.Contains("name=\"IntervalMinutes\" type=\"number\" min=\"5\" max=\"1440\" value=\"\"", html, StringComparison.Ordinal);
        Assert.Contains("da 5 a 1440; vuoto: predefinito 30", html, StringComparison.Ordinal);
        Assert.Contains("da 1 a 5; vuoto: predefinito 2", html, StringComparison.Ordinal);
        Assert.Contains("vuoto: predefinito 10.100.0.10", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Modifica_con_intervallo_proprio_e_ritorno_al_predefinito()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var server = await Dati.ReteAsync(app, "Server", "10.100.9.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        var pagina = $"/impostazioni/reti/{server}";

        Assert.Contains("value=\"Server\"", (await browser.GetAsync(pagina)).Html, StringComparison.Ordinal);

        var salvataggio = await browser.PostAsync(pagina, Modulo("Server A", "10.100.9.0/24", "", ("IntervalMinutes", "15")));

        Assert.Equal(HttpStatusCode.Redirect, salvataggio.Stato);
        Assert.Equal("/impostazioni", salvataggio.Destinazione);
        Assert.Contains("Rete Server A modificata", (await browser.GetAsync("/impostazioni")).Html, StringComparison.Ordinal);
        Assert.Equal(15, (await ParametriAsync(app, server)).IntervalMinutes);
        Assert.Contains("name=\"IntervalMinutes\" type=\"number\" min=\"5\" max=\"1440\" value=\"15\"", (await browser.GetAsync(pagina)).Html, StringComparison.Ordinal);

        await browser.PostAsync(pagina, Modulo("Server A", "10.100.9.0/24"));

        Assert.Null((await ParametriAsync(app, server)).IntervalMinutes);
    }

    [Fact]
    public async Task Un_parametro_fuori_intervallo_mostra_l_errore_e_non_salva_niente()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var server = await Dati.ReteAsync(app, "Server", "10.100.9.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var pagina = await browser.PostAsync($"/impostazioni/reti/{server}", Modulo("Server A", "10.100.9.0/24", "", ("IntervalMinutes", "15"), ("Attempts", "9")));

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("<span class=\"campo-errore\" id=\"errore-Attempts\">Il numero di tentativi deve essere tra 1 e 5: 9 non è ammesso.</span>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"Server A\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("name=\"Attempts\" type=\"number\" min=\"1\" max=\"5\" value=\"9\"", pagina.Html, StringComparison.Ordinal);
        await using var db = app.CreateContext();
        var rete = await db.Networks.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Server", rete.Nome);
        Assert.False(NetworkParameters.Of(rete).HasAny);
    }

    [Fact]
    public async Task Un_parametro_non_numerico_mostra_l_errore()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var pagina = await browser.PostAsync("/impostazioni/reti/nuova", Modulo("Server", "10.100.9.0/24", "", ("TimeoutMs", "tanto"), ("DnsServer", "dns.sit.local")));

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("<span class=\"campo-errore\" id=\"errore-TimeoutMs\">Scrivi un numero intero.</span>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("id=\"errore-DnsServer\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"tanto\"", pagina.Html, StringComparison.Ordinal);
        await using var db = app.CreateContext();
        Assert.Empty(db.Networks);
    }

    [Fact]
    public async Task Una_rete_sovrapposta_mostra_l_errore_accanto_al_campo_e_conserva_i_valori()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var pagina = await browser.PostAsync("/impostazioni/reti/nuova", Modulo("Nuova", "10.100.2.128/25", "secondo piano", ("IntervalMinutes", "15")));

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("<span class=\"campo-errore\" id=\"errore-Cidr\">La rete 10.100.2.128/25 si sovrappone alla rete Uffici (10.100.2.0/24).</span>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"Nuova\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"10.100.2.128/25\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"secondo piano\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"15\"", pagina.Html, StringComparison.Ordinal);
        await using var db = app.CreateContext();
        Assert.Equal(1, await db.Networks.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Disattiva_e_riattiva_dalle_impostazioni_senza_perdere_gli_ip()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var produzione = await Dati.ReteAsync(app, "Produzione", "10.100.5.0/24");
        await Dati.IpAsync(app, produzione, "10.100.5.1", 0);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var disattiva = await browser.PostAsync("/impostazioni", [new("Id", Id(produzione)), new("Attiva", "false")], "/impostazioni?handler=attiva");

        Assert.Equal(HttpStatusCode.Redirect, disattiva.Stato);
        Assert.Equal("/impostazioni", disattiva.Destinazione);
        var impostazioni = (await browser.GetAsync("/impostazioni")).Html;
        Assert.Contains("Rete Produzione disattivata", impostazioni, StringComparison.Ordinal);
        Assert.Equal("no", Celle.DellaRiga(impostazioni, "Produzione")[3]);
        Assert.Contains("10.100.5.1", (await browser.GetAsync("/ip")).Html, StringComparison.Ordinal);

        await browser.PostAsync("/impostazioni", [new("Id", Id(produzione)), new("Attiva", "true")], "/impostazioni?handler=attiva");
        Assert.Equal("sì", Celle.DellaRiga((await browser.GetAsync("/impostazioni")).Html, "Produzione")[3]);
    }

    [Fact]
    public async Task Una_rete_inesistente_risponde_non_trovato()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/impostazioni/reti/999")).Stato);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.PostAsync("/impostazioni/reti/nuova", Modulo("X", "10.1.1.0/24"), "/impostazioni/reti/999")).Stato);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.PostAsync("/impostazioni", [new("Id", "999"), new("Attiva", "false")], "/impostazioni?handler=attiva")).Stato);
    }

    [Fact]
    public async Task Il_lettore_non_modifica_le_reti()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);
        var pagina = $"/impostazioni/reti/{uffici}";

        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync("/impostazioni/reti/nuova")).Stato);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync(pagina)).Stato);
        var modifica = await browser.PostAsync("/", Modulo("Intrusa", "10.100.2.0/24"), pagina);
        var disattiva = await browser.PostAsync("/", [new("Id", Id(uffici)), new("Attiva", "false")], "/impostazioni?handler=attiva");

        Assert.Equal(HttpStatusCode.Forbidden, modifica.Stato);
        Assert.Equal(HttpStatusCode.Forbidden, disattiva.Stato);
        await using var db = app.CreateContext();
        var rete = await db.Networks.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(("Uffici", true), (rete.Nome, rete.Attiva));
    }

    [Fact]
    public async Task Il_tab_reti_e_le_sue_pagine_non_esistono_piu()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        foreach (var pagina in new[] { "/reti", $"/reti/{uffici}", "/reti/nuova", $"/reti/{uffici}/modifica" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(pagina)).Stato);
        }
    }
}
