using System.Net;
using IpMonitor.Core.Data;
using IpMonitor.Core.Users;

namespace IpMonitor.Service.Tests;

public class DettaglioIpTests
{
    /// <summary>10.100.2.15 con presenza di oggi, un nome cambiato e due cicli di scansione.</summary>
    private static async Task<int> IpDiProvaAsync(IpMonitorFactory app)
    {
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        var id = await Dati.IpAsync(app, uffici, "10.100.2.15", 0, "pc-new.sit.local", "00-11-22-33-44-55");
        var adesso = app.Time.GetUtcNow().UtcDateTime;
        await using var db = app.CreateContext();
        db.DailyPresence.Add(new DailyPresence { IpId = id, Data = new DateOnly(2026, 12, 10), Scansioni = 24, Risposte = 8 });
        db.HostnameHistory.AddRange(
            new HostnameHistory { IpId = id, Hostname = "pc-old.sit.local", VistoDal = adesso.AddDays(-60), VistoFinoAl = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc) },
            new HostnameHistory { IpId = id, Hostname = "pc-new.sit.local", VistoDal = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc) });
        var riuscito = new ScanRun { Inizio = adesso.AddHours(-1), Fine = adesso.AddHours(-1).AddMinutes(1), Esito = ScanOutcome.Ok };
        var fallito = new ScanRun { Inizio = adesso.AddHours(-2), Fine = adesso.AddHours(-2).AddMinutes(1), Esito = ScanOutcome.Ok };
        db.ScanRuns.AddRange(riuscito, fallito);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.PingSamples.AddRange(
            new PingSample { ScanRunId = riuscito.Id, IpId = id, Riuscito = true, RttMs = 2.5 },
            new PingSample { ScanRunId = fallito.Id, IpId = id, Riuscito = false });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return id;
    }

    [Fact]
    public async Task Un_ip_inesistente_da_non_trovato()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await browser.GetAsync("/ip/999");

        Assert.Equal(HttpStatusCode.NotFound, pagina.Stato);
        Assert.Contains("non trovata", pagina.Html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Mostra_dati_calendario_storico_e_ultime_risposte()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var id = await IpDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var html = (await browser.GetAsync($"/ip/{id}")).Html;

        Assert.Contains("10.100.2.15", html, StringComparison.Ordinal);
        Assert.Contains("00-11-22-33-44-55", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"presente\" title=\"10/12/2026: 8 risposte su 24 scansioni\"></span>", html, StringComparison.Ordinal);
        Assert.Contains("title=\"09/12/2026: non scansionato\"", html, StringComparison.Ordinal);
        Assert.True(
            html.IndexOf("pc-new.sit.local</td>", StringComparison.Ordinal) < html.IndexOf("pc-old.sit.local</td>", StringComparison.Ordinal),
            "Il nome più recente viene per primo");
        Assert.Contains("ancora in uso", html, StringComparison.Ordinal);
        Assert.Contains("01/12/2026 10:00", html, StringComparison.Ordinal);

        // 08:00 UTC sono le 09:00 a Roma; i tempi sono in formato italiano.
        Assert.Contains("10/12/2026 09:00", html, StringComparison.Ordinal);
        Assert.Contains("2,5 ms", html, StringComparison.Ordinal);
        Assert.Contains("Nessuno stato", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Senza_campioni_recenti_lo_dice()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        var id = await Dati.IpAsync(app, uffici, "10.100.2.1", null);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var html = (await browser.GetAsync($"/ip/{id}")).Html;

        Assert.Contains("Nessun risultato recente", html, StringComparison.Ordinal);
        Assert.Contains("mai visto", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task L_amministratore_salva_stato_e_nota()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var id = await IpDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore, "mrossi");

        var salvataggio = await browser.PostAsync($"/ip/{id}", ("Stato", "da_eliminare"), ("Nota", "PC dismesso a novembre"));

        Assert.Equal(HttpStatusCode.Redirect, salvataggio.Stato);
        Assert.Equal($"/ip/{id}", salvataggio.Destinazione);
        var html = (await browser.GetAsync($"/ip/{id}")).Html;
        Assert.Contains("<span class=\"etichetta da_eliminare\">Da eliminare</span>", html, StringComparison.Ordinal);
        Assert.Contains("PC dismesso a novembre", html, StringComparison.Ordinal);
        Assert.Contains("modificato da mrossi il 10/12/2026 10:00", html, StringComparison.Ordinal);
        Assert.Contains("Stato salvato.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_nota_troppo_lunga_viene_rifiutata()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var id = await IpDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var pagina = await browser.PostAsync($"/ip/{id}", ("Stato", "in_uso"), ("Nota", new string('x', 1001)));

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("al massimo 1.000 caratteri", pagina.Html, StringComparison.Ordinal);
        await using var db = app.CreateContext();
        Assert.Empty(db.IpStatuses);
    }

    [Fact]
    public async Task Il_lettore_vede_lo_stato_ma_non_lo_puo_cambiare()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var id = await IpDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await browser.GetAsync($"/ip/{id}");
        Assert.DoesNotContain("name=\"Stato\"", pagina.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Nota\"", pagina.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Nome\"", pagina.Html, StringComparison.Ordinal);

        // Il token del modulo di uscita vale anche qui: il rifiuto deve venire dal ruolo, non dal token.
        var modifica = await browser.PostAsync($"/ip/{id}", ("Stato", "liberato"), ("Nome", "Intruso"), ("Nota", "x"));

        Assert.Equal(HttpStatusCode.Forbidden, modifica.Stato);
        await using var db = app.CreateContext();
        Assert.Empty(db.IpStatuses);
    }

    [Fact]
    public async Task La_nota_e_mostrata_come_testo()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var id = await IpDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        await browser.PostAsync($"/ip/{id}", ("Stato", ""), ("Nota", "<script>alert(1)</script>"));
        var html = (await browser.GetAsync($"/ip/{id}")).Html;

        Assert.DoesNotContain("<script>alert(1)</script>", html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Il_nome_impostato_compare_nel_dettaglio_e_nell_elenco_e_si_puo_togliere()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var id = await IpDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore, "mrossi");

        Assert.Contains("name=\"Nome\" value=\"\"", (await browser.GetAsync($"/ip/{id}")).Html, StringComparison.Ordinal);
        var salvataggio = await browser.PostAsync($"/ip/{id}", ("Stato", ""), ("Nome", "PC Rossi contabilità"), ("Nota", ""));

        Assert.Equal(HttpStatusCode.Redirect, salvataggio.Stato);
        var dettaglio = (await browser.GetAsync($"/ip/{id}")).Html;
        Assert.Contains("<dd>PC Rossi contabilità <span class=\"tenue\">(pc-new.sit.local)</span></dd>", dettaglio, StringComparison.Ordinal);
        Assert.Contains("name=\"Nome\" value=\"PC Rossi contabilità\"", dettaglio, StringComparison.Ordinal);
        Assert.Contains("modificato da mrossi", dettaglio, StringComparison.Ordinal);
        var elenco = (await browser.GetAsync("/ip")).Html;
        Assert.Contains("PC Rossi contabilità", elenco, StringComparison.Ordinal);
        Assert.DoesNotContain("pc-new.sit.local", elenco, StringComparison.Ordinal);

        await browser.PostAsync($"/ip/{id}", ("Stato", ""), ("Nome", "  "), ("Nota", ""));

        Assert.Contains("<dd>pc-new.sit.local</dd>", (await browser.GetAsync($"/ip/{id}")).Html, StringComparison.Ordinal);
        Assert.Contains("pc-new.sit.local", (await browser.GetAsync("/ip")).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Senza_nome_dns_lo_dice_tra_parentesi()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        var id = await Dati.IpAsync(app, uffici, "10.100.2.40", 0);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        await browser.PostAsync($"/ip/{id}", ("Stato", ""), ("Nome", "Stampante 2° piano"), ("Nota", ""));

        Assert.Contains("<dd>Stampante 2° piano <span class=\"tenue\">(nessun nome DNS)</span></dd>", (await browser.GetAsync($"/ip/{id}")).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_nome_troppo_lungo_viene_rifiutato_e_resta_nel_modulo()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var id = await IpDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        var lungo = new string('x', 256);

        var pagina = await browser.PostAsync($"/ip/{id}", ("Stato", "in_uso"), ("Nome", lungo), ("Nota", "nota"));

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("Il nome può avere al massimo 255 caratteri: ne ha 256.", pagina.Html, StringComparison.Ordinal);
        Assert.Contains($"value=\"{lungo}\"", pagina.Html, StringComparison.Ordinal);
        await using var db = app.CreateContext();
        Assert.Empty(db.IpStatuses);
    }

    [Fact]
    public async Task Il_nome_e_mostrato_come_testo()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var id = await IpDiProvaAsync(app);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        await browser.PostAsync($"/ip/{id}", ("Stato", ""), ("Nome", "<b>pc</b>"), ("Nota", ""));

        foreach (var pagina in new[] { $"/ip/{id}", "/ip" })
        {
            var html = (await browser.GetAsync(pagina)).Html;
            Assert.DoesNotContain("<b>pc</b>", html, StringComparison.Ordinal);
            Assert.Contains("&lt;b&gt;pc&lt;/b&gt;", html, StringComparison.Ordinal);
        }
    }
}
