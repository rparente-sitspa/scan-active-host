using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using IpMonitor.Core.Data;
using IpMonitor.Core.Users;

namespace IpMonitor.Service.Tests;

public partial class ElencoIpTests
{
    /// <summary>Uffici: 4 IP visti 0, 40, 100 giorni fa e mai. Produzione: 1 IP visto 100 giorni fa.</summary>
    private static async Task<(int Uffici, int Produzione)> ReteDiProvaAsync(IpMonitorFactory app)
    {
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        var produzione = await Dati.ReteAsync(app, "Produzione", "10.100.5.0/24");
        await Dati.IpAsync(app, uffici, "10.100.2.15", 0, "pc-015.sit.local", "00-11-22-33-44-55");
        await Dati.IpAsync(app, uffici, "10.100.2.20", 40, "=cmd.sit.local");
        await Dati.IpAsync(app, uffici, "10.100.2.9", 100);
        await Dati.IpAsync(app, uffici, "10.100.2.200", null);
        await Dati.IpAsync(app, produzione, "10.100.5.1", 100);
        return (uffici, produzione);
    }

    private static List<string> Indirizzi(string html) =>
        [.. LinkIp().Matches(html).Select(m => m.Groups[1].Value)];

    [Fact]
    public async Task Il_dettaglio_della_rete_mostra_i_conteggi_con_i_link_all_elenco_filtrato()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var (uffici, _) = await ReteDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await browser.GetAsync($"/reti/{uffici}");

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("Uffici", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("10.100.2.0/24", pagina.Html, StringComparison.Ordinal);
        Assert.Contains($"<a href=\"/ip?rete={uffici}\">4</a>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains($"<a href=\"/ip?rete={uffici}&amp;visto=entro&amp;giorni=7\">1</a>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains($"<a href=\"/ip?rete={uffici}&amp;visto=oltre&amp;giorni=90\">1</a>", pagina.Html, StringComparison.Ordinal);
        Assert.Contains($"<a href=\"/ip?rete={uffici}&amp;visto=mai\">1</a>", pagina.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Il_link_del_dettaglio_della_rete_apre_tante_righe_quante_ne_conta()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var (uffici, _) = await ReteDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await browser.GetAsync($"/ip?rete={uffici}&visto=oltre&giorni=30");

        Assert.Equal(["10.100.2.9", "10.100.2.20"], Indirizzi(pagina.Html));
        Assert.Contains("2 IP su 5", pagina.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Il_tab_reti_e_la_home_segnalano_le_scansioni_ferme()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await using (var db = app.CreateContext())
        {
            var inizio = app.Time.GetUtcNow().UtcDateTime.AddHours(-3);
            db.ScanRuns.Add(new ScanRun { Inizio = inizio, Fine = inizio.AddMinutes(1), Esito = ScanOutcome.Ok });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        foreach (var indirizzo in new[] { "/reti", "/" })
        {
            var pagina = await browser.GetAsync(indirizzo);

            // 06:00 UTC sono le 07:00 a Roma.
            Assert.Contains("oggi 07:00, ok", pagina.Html, StringComparison.Ordinal);
            Assert.Contains("sembrano ferme", pagina.Html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task L_elenco_mostra_le_colonne_e_i_valori_mancanti()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await ReteDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await browser.GetAsync("/ip");

        Assert.Equal(["10.100.2.9", "10.100.2.15", "10.100.2.20", "10.100.2.200", "10.100.5.1"], Indirizzi(pagina.Html));
        Assert.Contains("5 IP su 5", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("pc-015.sit.local", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("00-11-22-33-44-55", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("10/12/2026 10:00", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("mai visto", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("n.d.", pagina.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task L_elenco_applica_filtri_e_ordinamento_dall_indirizzo()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var (uffici, produzione) = await ReteDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await browser.GetAsync($"/ip?rete={uffici}&rete={produzione}&visto=oltre&giorni=90&ordina=indirizzo&verso=desc");

        Assert.Equal(["10.100.5.1", "10.100.2.9"], Indirizzi(pagina.Html));
        Assert.Contains("2 IP su 5", pagina.Html, StringComparison.Ordinal);
        Assert.Contains($"<option value=\"{uffici}\" selected=\"selected\">Uffici</option>", pagina.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_valore_non_valido_nell_indirizzo_viene_ignorato()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await ReteDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await browser.GetAsync("/ip?visto=oltre&giorni=-5&rete=abc&stato=boh&ordina=xyz");

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("5 IP su 5", pagina.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Le_intestazioni_ordinano_e_invertono_il_verso()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var (uffici, _) = await ReteDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await browser.GetAsync($"/ip?rete={uffici}&ordina=giorni_fa");

        Assert.Contains($"href=\"/ip?rete={uffici}&amp;ordina=giorni_fa&amp;verso=desc\"", pagina.Html, StringComparison.Ordinal);
        Assert.Contains($"href=\"/ip?rete={uffici}&amp;ordina=nome\"", pagina.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task L_esportazione_csv_ha_le_stesse_righe_della_pagina()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var (uffici, _) = await ReteDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);
        var query = $"rete={uffici}&ordina=giorni_fa&verso=desc";

        var pagina = await browser.GetAsync($"/ip?{query}");
        var csv = await browser.GetAsync($"/ip/esporta?{query}");

        Assert.Contains($"href=\"/ip/esporta?rete={uffici}&amp;ordina=giorni_fa&amp;verso=desc\"", pagina.Html, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, csv.Stato);
        Assert.Equal("text/csv", csv.Risposta.Content.Headers.ContentType?.MediaType);
        Assert.Equal("ip-monitor-20261210-1000.csv", csv.Risposta.Content.Headers.ContentDisposition?.FileNameStar ?? csv.Risposta.Content.Headers.ContentDisposition?.FileName);

        var contenuto = await csv.Risposta.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        var righe = Encoding.UTF8.GetString(contenuto, 3, contenuto.Length - 3).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(Indirizzi(pagina.Html), righe[1..].Select(r => r.Split(';')[0]));
        Assert.Contains(righe, r => r.Contains(";'=cmd.sit.local;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Senza_login_l_elenco_e_l_esportazione_rimandano_all_accesso()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = new Browser(app);

        foreach (var indirizzo in new[] { "/", "/ip", "/ip/esporta" })
        {
            var pagina = await browser.GetAsync(indirizzo);
            Assert.Equal(HttpStatusCode.Redirect, pagina.Stato);
            Assert.StartsWith("http://localhost/accesso", pagina.Destinazione, StringComparison.Ordinal);
        }
    }

    [GeneratedRegex("<a href=\"/ip/\\d+\">([0-9.]+)</a>")]
    private static partial Regex LinkIp();
}
