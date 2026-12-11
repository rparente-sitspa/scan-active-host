using System.Globalization;
using System.Net;
using IpMonitor.Core.Users;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Tests;

/// <summary>Tab Reti: elenco e dettaglio per tutti, nuova rete e modifica per l'amministratore (spec riepilogo-reti, amministrazione).</summary>
public class RetiTests
{
    private static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

    private static async Task<int> UfficiConDueIpAsync(IpMonitorFactory app)
    {
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        await Dati.IpAsync(app, uffici, "10.100.2.1", 0);
        await Dati.IpAsync(app, uffici, "10.100.2.2", null);
        await using var db = app.CreateContext();
        var rete = await db.Networks.SingleAsync(n => n.Id == uffici, TestContext.Current.CancellationToken);
        rete.Descrizione = "Piano terra";
        rete.CollegataAlServer = true;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return uffici;
    }

    [Fact]
    public async Task Il_lettore_vede_tutte_le_reti_con_usati_e_liberi()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await UfficiConDueIpAsync(app);
        await Dati.ReteAsync(app, "Vecchia", "10.100.9.0/24", attiva: false);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await browser.GetAsync("/reti");

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Equal(["Uffici", "10.100.2.0/24", "Piano terra", "sì", "sì", "1", "253"], Celle.DellaRiga(pagina.Html, "Uffici"));
        Assert.Equal(["Vecchia", "10.100.9.0/24", "", "no", "no", "0", "254"], Celle.DellaRiga(pagina.Html, "Vecchia"));
        Assert.Contains($"<a href=\"/reti/{uffici}\">Uffici</a>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("Ultima scansione: nessuna scansione eseguita", pagina.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/reti/nuova\"", pagina.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task L_amministratore_trova_il_pulsante_nuova_rete()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        Assert.Contains("href=\"/reti/nuova\"", (await browser.GetAsync("/reti")).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Il_dettaglio_mostra_i_dati_della_rete_e_usati_e_liberi()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await UfficiConDueIpAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await browser.GetAsync($"/reti/{uffici}");

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("<h1>Uffici</h1>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("Piano terra", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("<meter min=\"0\" max=\"254\" value=\"1\">0%</meter>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("<strong>253</strong> liberi", pagina.Html, StringComparison.Ordinal);
        Assert.DoesNotContain($"href=\"/reti/{uffici}/modifica\"", pagina.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("handler=attiva", pagina.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_rete_inesistente_risponde_non_trovato()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/reti/999")).Stato);
    }

    [Fact]
    public async Task Nuova_rete_porta_al_dettaglio_con_il_cidr_normalizzato()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var salvataggio = await browser.PostAsync("/reti/nuova", ("Nome", "Produzione"), ("Cidr", "10.100.5.77/24"), ("Descrizione", ""));

        Assert.Equal(HttpStatusCode.Redirect, salvataggio.Stato);
        await using var db = app.CreateContext();
        var rete = await db.Networks.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(("10.100.5.0/24", true), (rete.Cidr, rete.Attiva));
        Assert.Equal($"/reti/{rete.Id}", salvataggio.Destinazione);
        var dettaglio = (await browser.GetAsync($"/reti/{rete.Id}")).Html;
        Assert.Contains("Rete Produzione aggiunta", dettaglio, StringComparison.Ordinal);
        Assert.Contains("10.100.5.0/24", dettaglio, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_rete_sovrapposta_mostra_l_errore_accanto_al_campo_e_conserva_i_valori()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var pagina = await browser.PostAsync("/reti/nuova", ("Nome", "Nuova"), ("Cidr", "10.100.2.128/25"), ("Descrizione", "secondo piano"));

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("<span class=\"campo-errore\" id=\"errore-Cidr\">La rete 10.100.2.128/25 si sovrappone alla rete Uffici (10.100.2.0/24).</span>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"Nuova\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"10.100.2.128/25\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"secondo piano\"", pagina.Html, StringComparison.Ordinal);
        await using var db = app.CreateContext();
        Assert.Equal(1, await db.Networks.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Modifica_una_rete_dal_dettaglio()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        Assert.Contains($"href=\"/reti/{uffici}/modifica\"", (await browser.GetAsync($"/reti/{uffici}")).Html, StringComparison.Ordinal);
        var modulo = await browser.GetAsync($"/reti/{uffici}/modifica");
        Assert.Contains("value=\"Uffici\"", modulo.Html, StringComparison.Ordinal);

        var salvataggio = await browser.PostAsync($"/reti/{uffici}/modifica", ("Nome", "Uffici sede"), ("Cidr", "10.100.2.0/23"), ("Descrizione", ""));

        Assert.Equal(HttpStatusCode.Redirect, salvataggio.Stato);
        Assert.Equal($"/reti/{uffici}", salvataggio.Destinazione);
        Assert.Contains("Rete Uffici sede modificata", (await browser.GetAsync($"/reti/{uffici}")).Html, StringComparison.Ordinal);
        await using var db = app.CreateContext();
        var rete = await db.Networks.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(("Uffici sede", "10.100.2.0/23"), (rete.Nome, rete.Cidr));
    }

    [Fact]
    public async Task Un_errore_nella_modifica_conserva_i_valori()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var pagina = await browser.PostAsync($"/reti/{uffici}/modifica", ("Nome", "Uffici"), ("Cidr", "10.100.2.0/8"), ("Descrizione", ""));

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("id=\"errore-Cidr\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("value=\"10.100.2.0/8\"", pagina.Html, StringComparison.Ordinal);
        await using var db = app.CreateContext();
        Assert.Equal("10.100.2.0/24", (await db.Networks.SingleAsync(TestContext.Current.CancellationToken)).Cidr);
    }

    [Fact]
    public async Task Modifica_di_una_rete_inesistente_risponde_non_trovato()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/reti/999/modifica")).Stato);
    }

    [Fact]
    public async Task Disattiva_e_riattiva_dal_dettaglio_senza_perdere_gli_ip()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var produzione = await Dati.ReteAsync(app, "Produzione", "10.100.5.0/24");
        await Dati.IpAsync(app, produzione, "10.100.5.1", 0);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        var dettaglio = $"/reti/{produzione}";

        var disattiva = await browser.PostAsync(dettaglio, [new("Attiva", "false")], $"{dettaglio}?handler=attiva");

        Assert.Equal(HttpStatusCode.Redirect, disattiva.Stato);
        Assert.Equal(dettaglio, disattiva.Destinazione);
        Assert.Contains("Rete Produzione disattivata", (await browser.GetAsync(dettaglio)).Html, StringComparison.Ordinal);
        Assert.Equal("no", Celle.DellaRiga((await browser.GetAsync("/reti")).Html, "Produzione")[3]);
        Assert.Contains("10.100.5.1", (await browser.GetAsync("/ip")).Html, StringComparison.Ordinal);

        await browser.PostAsync(dettaglio, [new("Attiva", "true")], $"{dettaglio}?handler=attiva");
        Assert.Equal("sì", Celle.DellaRiga((await browser.GetAsync("/reti")).Html, "Produzione")[3]);
    }

    [Fact]
    public async Task Il_lettore_non_modifica_le_reti()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);
        var dettaglio = $"/reti/{uffici}";

        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync("/reti/nuova")).Stato);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync($"{dettaglio}/modifica")).Stato);
        var modifica = await browser.PostAsync(dettaglio, [new("Nome", "Intrusa"), new("Cidr", "10.100.2.0/24")], $"{dettaglio}/modifica");
        var disattiva = await browser.PostAsync(dettaglio, [new("Attiva", "false")], $"{dettaglio}?handler=attiva");

        Assert.Equal(HttpStatusCode.Forbidden, modifica.Stato);
        Assert.Equal(HttpStatusCode.Forbidden, disattiva.Stato);
        await using var db = app.CreateContext();
        var rete = await db.Networks.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(("Uffici", true), (rete.Nome, rete.Attiva));
    }

    [Fact]
    public async Task La_vecchia_pagina_di_modifica_non_esiste_piu()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var pagina = await browser.GetAsync($"/reti?modifica={Id(uffici)}");

        Assert.DoesNotContain("value=\"Uffici\"", pagina.Html, StringComparison.Ordinal);
    }
}
