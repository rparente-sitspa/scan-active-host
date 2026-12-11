using System.Net;
using IpMonitor.Core.Users;

namespace IpMonitor.Service.Tests;

public class AccessoTests
{
    [Fact]
    public async Task Senza_login_si_va_alla_pagina_di_accesso_e_poi_a_quella_chiesta()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await Utenti.CreaAsync(app, "mario", Roles.Lettore);
        using var browser = new Browser(app);

        var anonimo = await browser.GetAsync("/ip?rete=1");
        Assert.Equal(HttpStatusCode.Redirect, anonimo.Stato);
        Assert.StartsWith("http://localhost/accesso?ReturnUrl=", anonimo.Destinazione, StringComparison.Ordinal);

        var login = await browser.AccediAsync("Mario", Utenti.Password, "/accesso?ReturnUrl=%2Fip%3Frete%3D1");

        Assert.Equal(HttpStatusCode.Redirect, login.Stato);
        Assert.Equal("/ip?rete=1", login.Destinazione);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/ip?rete=1")).Stato);
    }

    [Fact]
    public async Task Un_indirizzo_di_ritorno_esterno_viene_ignorato()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await Utenti.CreaAsync(app, "mario", Roles.Lettore);
        using var browser = new Browser(app);

        var login = await browser.AccediAsync("mario", Utenti.Password, "/accesso?ReturnUrl=https%3A%2F%2Fesempio.it%2F");

        Assert.Equal("/", login.Destinazione);
    }

    [Fact]
    public async Task Credenziali_errate_danno_sempre_lo_stesso_messaggio()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await Utenti.CreaAsync(app, "mario", Roles.Lettore);
        await Utenti.CreaAsync(app, "spento", Roles.Lettore);
        await Utenti.ModificaAsync(app, "spento", u => u.Attivo = false);
        using var browser = new Browser(app);

        foreach (var (utente, password) in new[] { ("nessuno", Utenti.Password), ("mario", "password-sbagliata"), ("spento", Utenti.Password) })
        {
            var pagina = await browser.AccediAsync(utente, password);
            Assert.Equal(HttpStatusCode.OK, pagina.Stato);
            Assert.Contains("Utente o password non validi", pagina.Html, StringComparison.Ordinal);
        }

        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/")).Stato);
    }

    [Fact]
    public async Task L_uscita_chiude_la_sessione_e_accetta_solo_post()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        Assert.NotEqual(HttpStatusCode.Redirect, (await browser.GetAsync("/uscita")).Stato);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/")).Stato);

        var uscita = await browser.PostAsync("/", [], azione: "/uscita");

        Assert.Equal(HttpStatusCode.Redirect, uscita.Stato);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/")).Stato);
    }

    [Fact]
    public async Task Il_cookie_di_sessione_non_e_leggibile_dagli_script()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        await Utenti.CreaAsync(app, "mario", Roles.Lettore);
        using var browser = new Browser(app);

        var login = await browser.AccediAsync("mario", Utenti.Password);

        var cookie = Assert.Single(login.Risposta.Headers.GetValues("Set-Cookie"), c => c.StartsWith("IpMonitor=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
    }
}

public class SessioneTests
{
    [Fact]
    public async Task La_sessione_scade_dopo_8_ore_senza_richieste()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        app.Time.Advance(TimeSpan.FromHours(8) + TimeSpan.FromMinutes(1));

        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/")).Stato);
    }

    [Fact]
    public async Task Ogni_richiesta_sposta_in_avanti_la_scadenza()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        for (var i = 0; i < 3; i++)
        {
            app.Time.Advance(TimeSpan.FromHours(7));
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/")).Stato);
        }
    }

    [Fact]
    public async Task Un_utente_disattivato_perde_la_sessione_alla_richiesta_successiva()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        await Utenti.ModificaAsync(app, "mario", u =>
        {
            u.Attivo = false;
            u.SecurityStamp = "nuovo";
        });

        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/")).Stato);
    }

    [Fact]
    public async Task Un_cambio_di_ruolo_chiude_la_sessione()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        await Utenti.ModificaAsync(app, "mario", u =>
        {
            u.Ruolo = Roles.Lettore;
            u.SecurityStamp = "nuovo";
        });

        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/scansioni")).Stato);
    }
}

public class RuoliTests
{
    public static readonly TheoryData<string> PagineAmministrazione = ["/impostazioni/reti/nuova", "/scansioni", "/utenti", "/impostazioni"];

    [Theory]
    [MemberData(nameof(PagineAmministrazione))]
    public async Task Il_lettore_non_apre_le_pagine_di_amministrazione(string pagina)
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var risposta = await browser.GetAsync(pagina);

        Assert.Equal(HttpStatusCode.Forbidden, risposta.Stato);
        Assert.Contains("Accesso negato", risposta.Html, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(PagineAmministrazione))]
    public async Task Il_lettore_non_invia_modifiche_alle_pagine_di_amministrazione(string pagina)
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var risposta = await browser.PostAsync("/", [new("Nome", "Nuova"), new("Cidr", "10.1.1.0/24"), new("Utente", "intruso"), new("Ruolo", Roles.Amministratore), new("PasswordIniziale", "password-intrusa")], azione: pagina);

        Assert.Equal(HttpStatusCode.Forbidden, risposta.Stato);
        await using var db = app.CreateContext();
        Assert.Empty(db.Networks);
        Assert.DoesNotContain(db.Users, u => u.Utente == "intruso");
        Assert.Equal(0, app.Scansione.Richieste);
    }

    [Fact]
    public async Task L_amministratore_apre_le_pagine_di_amministrazione()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        foreach (var pagina in PagineAmministrazione)
        {
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(pagina)).Stato);
        }
    }

    [Fact]
    public async Task Il_menu_del_lettore_non_mostra_le_voci_di_amministrazione()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var lettore = await Utenti.BrowserConAsync(app, Roles.Lettore, "lettore");
        using var admin = await Utenti.BrowserConAsync(app, Roles.Amministratore, "capo");

        var menuLettore = (await lettore.GetAsync("/")).Html;
        var menuAdmin = (await admin.GetAsync("/")).Html;

        foreach (var voce in new[] { "href=\"/scansioni\"", "href=\"/utenti\"", "href=\"/impostazioni\"" })
        {
            Assert.DoesNotContain(voce, menuLettore, StringComparison.Ordinal);
            Assert.Contains(voce, menuAdmin, StringComparison.Ordinal);
        }

        foreach (var voce in new[] { ">Home</a>", "href=\"/ip\"" })
        {
            Assert.Contains(voce, menuLettore, StringComparison.Ordinal);
            Assert.Contains(voce, menuAdmin, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("href=\"/reti\"", menuLettore, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/reti\"", menuAdmin, StringComparison.Ordinal);
    }
}

public class CambioPasswordTests
{
    private static async Task<string> PasswordDiAdminAsync(IpMonitorFactory app)
    {
        using var avvio = new Browser(app);
        await avvio.GetAsync("/health"); // avvia il server, che crea "admin"
        var file = await File.ReadAllLinesAsync(Path.Combine(app.DataDirectory, UserService.InitialPasswordFileName), TestContext.Current.CancellationToken);
        return file.Single(l => l.StartsWith("Password iniziale: ", StringComparison.Ordinal))["Password iniziale: ".Length..];
    }

    [Fact]
    public async Task Admin_appena_creato_deve_cambiare_la_password_da_ogni_pagina()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var password = await PasswordDiAdminAsync(app);
        using var browser = new Browser(app);

        await browser.AccediAsync("admin", password);

        foreach (var pagina in new[] { "/", "/ip", "/impostazioni", "/utenti" })
        {
            var risposta = await browser.GetAsync(pagina);
            Assert.Equal(HttpStatusCode.Redirect, risposta.Stato);
            Assert.Equal("/password", risposta.Destinazione);
        }

        var cambio = await browser.PostAsync("/password", ("Attuale", password), ("Nuova", "la-mia-password-1"), ("Conferma", "la-mia-password-1"));

        Assert.Equal(HttpStatusCode.Redirect, cambio.Stato);
        Assert.Equal("/", cambio.Destinazione);
        var home = await browser.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.Stato);
        Assert.Contains("Password cambiata", home.Html, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(app.DataDirectory, UserService.InitialPasswordFileName)));
    }

    [Theory]
    [InlineData("password-sbagliata", "la-mia-password-1", "la-mia-password-1", "La password attuale non è corretta")]
    [InlineData(Utenti.Password, Utenti.Password, Utenti.Password, "diversa da quella attuale")]
    [InlineData(Utenti.Password, "la-mia-password-1", "un-altra-password", "non coincidono")]
    [InlineData(Utenti.Password, "corta", "corta", "almeno 10 caratteri")]
    public async Task Il_cambio_viene_rifiutato_con_un_messaggio(string attuale, string nuova, string conferma, string messaggio)
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        var pagina = await browser.PostAsync("/password", ("Attuale", attuale), ("Nuova", nuova), ("Conferma", conferma));

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains(messaggio, System.Net.WebUtility.HtmlDecode(pagina.Html), StringComparison.Ordinal);
        Assert.True(PasswordHasher.Verify(Utenti.Password, (await Utenti.LeggiAsync(app, "mario")).HashPassword));
    }

    [Fact]
    public async Task Dopo_il_cambio_la_sessione_resta_aperta()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Lettore);

        await browser.PostAsync("/password", ("Attuale", Utenti.Password), ("Nuova", "la-mia-password-1"), ("Conferma", "la-mia-password-1"));

        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/ip")).Stato);
    }
}

public class AntifalsificazioneTests
{
    [Fact]
    public async Task Una_post_senza_token_viene_rifiutata_e_non_modifica_nulla()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var risposta = await browser.PostAsync("/utenti", [new("handler", "crea"), new("Utente", "intruso"), new("Ruolo", Roles.Lettore), new("PasswordIniziale", "password-intrusa")], conToken: false);

        Assert.Equal(HttpStatusCode.BadRequest, risposta.Stato);
        await using var db = app.CreateContext();
        Assert.DoesNotContain(db.Users, u => u.Utente == "intruso");
    }
}
