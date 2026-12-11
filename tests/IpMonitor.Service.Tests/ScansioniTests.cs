using System.Net;
using IpMonitor.Core.Data;
using IpMonitor.Core.Users;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Tests;

/// <summary>Storico, "Scansiona ora", dettaglio ed eliminazione dei cicli (spec amministrazione).</summary>
public class ScansioniTests
{
    // L'orologio del sito è fermo al 10/12/2026 12:00 UTC, a Roma le 13:00.
    private static readonly DateTime s_ieri = new(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc);

    private static async Task<int> ReteAsync(IpMonitorFactory app, string nome, string cidr, bool attiva = true)
    {
        await using var db = app.CreateContext();
        var rete = new Network { Nome = nome, Cidr = cidr, Attiva = attiva, CreataIl = s_ieri.AddDays(-30) };
        db.Networks.Add(rete);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return rete.Id;
    }

    /// <summary>Un ciclo concluso su una rete, con un campione per ogni indirizzo: true se ha risposto.</summary>
    private static async Task<int> CicloAsync(IpMonitorFactory app, DateTime inizio, int? rete, params (string Indirizzo, bool Risposto)[] campioni)
    {
        await using var db = app.CreateContext();
        var ciclo = new ScanRun
        {
            Inizio = inizio,
            Fine = inizio.AddMinutes(1),
            Esito = ScanOutcome.Ok,
            IpControllati = campioni.Length,
            IpAttivi = campioni.Count(c => c.Risposto),
        };
        db.ScanRuns.Add(ciclo);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        if (rete is { } r)
        {
            db.ScanRunNetworks.Add(new ScanRunNetwork { ScanRunId = ciclo.Id, NetworkId = r });
            foreach (var (indirizzo, risposto) in campioni)
            {
                var ip = new IpAddress
                {
                    NetworkId = r,
                    Indirizzo = indirizzo,
                    IndirizzoNum = Core.Networking.Ipv4.Parse(indirizzo),
                    PrimoVisto = risposto ? inizio : null,
                    UltimoVisto = risposto ? inizio : null,
                };
                db.IpAddresses.Add(ip);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
                db.PingSamples.Add(new PingSample { ScanRunId = ciclo.Id, IpId = ip.Id, Riuscito = risposto, RttMs = risposto ? 2 : null });
                db.DailyPresence.Add(new DailyPresence { IpId = ip.Id, Data = DateOnly.FromDateTime(inizio), Scansioni = 1, Risposte = risposto ? 1 : 0 });
            }
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return ciclo.Id;
    }

    private static async Task<bool> EsisteAsync(IpMonitorFactory app, int ciclo)
    {
        await using var db = app.CreateContext();
        return await db.ScanRuns.AnyAsync(r => r.Id == ciclo, TestContext.Current.CancellationToken);
    }

    // --- Storico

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

        Assert.Equal(["09/12/2026 20:00", "09/12/2026 20:02", "2 min 5 s", "ok", "non registrate", "254", "41"], Celle.DellaRiga(html, "09/12/2026 20:00"));
        Assert.Equal(["10/12/2026 07:45", "", "", "in corso", "non registrate", "0", "0"], Celle.DellaRiga(html, "10/12/2026 07:45"));
        Assert.Contains("Nessuna scansione dalle 20:00 alle 07:00", html, StringComparison.Ordinal);
        Assert.True(
            html.IndexOf("10/12/2026 07:00", StringComparison.Ordinal) < html.IndexOf("Nessuna scansione", StringComparison.Ordinal)
            && html.IndexOf("Nessuna scansione", StringComparison.Ordinal) < html.IndexOf("09/12/2026 20:00", StringComparison.Ordinal),
            "Il buco sta tra i due cicli");
    }

    [Fact]
    public async Task Lo_storico_mostra_le_reti_e_porta_al_dettaglio()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await ReteAsync(app, "Uffici", "10.100.2.0/24");
        var ciclo = await CicloAsync(app, s_ieri, uffici, ("10.100.2.1", true));
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var html = (await browser.GetAsync("/scansioni")).Html;

        Assert.Equal("Uffici", Celle.DellaRiga(html, "09/12/2026 10:00")[4]);
        Assert.Contains($"href=\"/scansioni/{ciclo}\"", html, StringComparison.Ordinal);
    }

    // --- Scansiona ora

    [Fact]
    public async Task Il_modulo_ha_una_casella_per_ogni_rete_attiva_e_tutte_le_reti()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await ReteAsync(app, "Uffici", "10.100.2.0/24");
        await ReteAsync(app, "Ospiti", "10.100.9.0/24", attiva: false);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var html = (await browser.GetAsync("/scansioni")).Html;

        Assert.Contains($"name=\"Reti\" value=\"{uffici}\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ospiti", html, StringComparison.Ordinal);
        Assert.Contains("Tutte le reti attive", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scansiona_ora_su_tutte_le_reti_attive()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var avvio = await browser.PostAsync("/scansioni", [new("Tutte", "true")], "/scansioni?handler=scansiona");

        Assert.Equal(HttpStatusCode.Redirect, avvio.Stato);
        Assert.Null(Assert.Single(app.Scansione.Reti));
        Assert.Contains("Scansione avviata", (await browser.GetAsync("/scansioni")).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scansiona_ora_sulle_reti_scelte()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await ReteAsync(app, "Uffici", "10.100.2.0/24");
        await ReteAsync(app, "Produzione", "10.100.3.0/24");
        var server = await ReteAsync(app, "Server", "10.100.4.0/24");
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        await browser.PostAsync("/scansioni", [new("Reti", $"{uffici}"), new("Reti", $"{server}")], "/scansioni?handler=scansiona");

        Assert.Equal([uffici, server], Assert.IsType<int[]>(Assert.Single(app.Scansione.Reti)));
        Assert.Contains("Scansione avviata", (await browser.GetAsync("/scansioni")).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scansiona_ora_senza_reti_scelte_chiede_di_sceglierne_una()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        await browser.PostAsync("/scansioni", [], "/scansioni?handler=scansiona");

        Assert.Equal(0, app.Scansione.Richieste);
        Assert.Contains("Scegli almeno una rete", (await browser.GetAsync("/scansioni")).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scansiona_ora_con_un_ciclo_in_corso_non_ne_avvia_un_altro()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        app.Scansione.IsRunning = true;
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        await browser.PostAsync("/scansioni", [new("Tutte", "true")], "/scansioni?handler=scansiona");

        Assert.Equal(0, app.Scansione.Richieste);
        Assert.Contains("Una scansione è già in corso", (await browser.GetAsync("/scansioni")).Html, StringComparison.Ordinal);
    }

    // --- Dettaglio

    [Fact]
    public async Task Il_dettaglio_mostra_le_reti_e_l_esito_di_ogni_ip()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await ReteAsync(app, "Uffici", "10.100.2.0/24");
        var ciclo = await CicloAsync(app, s_ieri, uffici, ("10.100.2.10", false), ("10.100.2.2", true));
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var html = (await browser.GetAsync($"/scansioni/{ciclo}")).Html;

        Assert.Equal(["Uffici", "10.100.2.0/24", "2", "1"], Celle.DellaRiga(html, "10.100.2.0/24"));
        Assert.Equal(["10.100.2.2", "Uffici", "sì", "2 ms"], Celle.DellaRiga(html, "10.100.2.2<"));
        Assert.Equal(["10.100.2.10", "Uffici", "no", ""], Celle.DellaRiga(html, "10.100.2.10<"));
        Assert.True(html.IndexOf("10.100.2.2<", StringComparison.Ordinal) < html.IndexOf("10.100.2.10<", StringComparison.Ordinal), "In ordine di indirizzo");
        Assert.Contains($"href=\"/scansioni/{ciclo}/elimina\"", html, StringComparison.Ordinal);
        Assert.Contains("Elimina questa scansione", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Il_dettaglio_di_un_ciclo_oltre_la_conservazione_non_offre_l_eliminazione()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var ciclo = await CicloAsync(app, s_ieri.AddDays(-200), null);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var html = (await browser.GetAsync($"/scansioni/{ciclo}")).Html;

        Assert.Contains("I risultati per IP non sono più disponibili", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Elimina questa scansione", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/scansioni/999")]
    [InlineData("/scansioni/999/elimina")]
    public async Task Un_ciclo_inesistente_da_404(string indirizzo)
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(indirizzo)).Stato);
    }

    [Fact]
    public async Task Il_lettore_non_vede_dettaglio_ed_eliminazione()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var ciclo = await CicloAsync(app, s_ieri, null);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync($"/scansioni/{ciclo}")).Stato);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync($"/scansioni/{ciclo}/elimina")).Stato);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.PostAsync("/", [], $"/scansioni/{ciclo}/elimina")).Stato);
        Assert.True(await EsisteAsync(app, ciclo));
    }

    // --- Eliminazione

    [Fact]
    public async Task La_conferma_mostra_cosa_verra_cancellato_e_permette_di_annullare()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await ReteAsync(app, "Uffici", "10.100.2.0/24");
        var ciclo = await CicloAsync(app, s_ieri, uffici, ("10.100.2.2", true));
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var html = (await browser.GetAsync($"/scansioni/{ciclo}/elimina")).Html;

        Assert.Contains("09/12/2026 10:00", html, StringComparison.Ordinal);
        Assert.Contains("Uffici", html, StringComparison.Ordinal);
        Assert.Contains($"<a href=\"/scansioni/{ciclo}\">Annulla</a>", html, StringComparison.Ordinal);
        Assert.True(await EsisteAsync(app, ciclo));
    }

    [Fact]
    public async Task L_eliminazione_confermata_torna_allo_storico()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await ReteAsync(app, "Uffici", "10.100.2.0/24");
        var ciclo = await CicloAsync(app, s_ieri, uffici, ("10.100.2.2", true));
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var esito = await browser.PostAsync($"/scansioni/{ciclo}/elimina", []);

        Assert.Equal(HttpStatusCode.Redirect, esito.Stato);
        Assert.Equal("/scansioni", esito.Destinazione);
        Assert.False(await EsisteAsync(app, ciclo));
        var html = (await browser.GetAsync("/scansioni")).Html;
        Assert.Contains("Scansione eliminata", html, StringComparison.Ordinal);
        Assert.DoesNotContain("09/12/2026 10:00", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task L_eliminazione_con_un_ciclo_in_corso_viene_rifiutata()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var ciclo = await CicloAsync(app, s_ieri, null);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        app.Scansione.IsRunning = true;

        var esito = await browser.PostAsync($"/scansioni/{ciclo}/elimina", []);

        Assert.Equal($"/scansioni/{ciclo}", esito.Destinazione);
        Assert.True(await EsisteAsync(app, ciclo));
        Assert.Contains("Una scansione è in corso: riprova quando è finita", (await browser.GetAsync($"/scansioni/{ciclo}")).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task L_eliminazione_di_un_ciclo_oltre_la_conservazione_viene_rifiutata()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var ciclo = await CicloAsync(app, s_ieri.AddDays(-200), null);
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var conferma = (await browser.GetAsync($"/scansioni/{ciclo}/elimina")).Html;
        var esito = await browser.PostAsync($"/scansioni/{ciclo}/elimina", []);

        Assert.DoesNotContain("<button type=\"submit\">Elimina", conferma, StringComparison.Ordinal);
        Assert.Equal($"/scansioni/{ciclo}", esito.Destinazione);
        Assert.True(await EsisteAsync(app, ciclo));
    }
}
