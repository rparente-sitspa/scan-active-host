using System.Globalization;
using System.Net;
using IpMonitor.Core.Users;

namespace IpMonitor.Service.Tests;

public class UtentiTests
{
    private static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

    private static string Testo(Pagina pagina) => WebUtility.HtmlDecode(pagina.Html);

    [Fact]
    public async Task Elenca_gli_utenti_con_ruolo_e_stato()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var browser = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        await Utenti.CreaAsync(app, "lbianchi", Roles.Lettore);
        await Utenti.ModificaAsync(app, "lbianchi", u => u.Attivo = false);

        var pagina = await browser.GetAsync("/utenti");

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("lbianchi", pagina.Html, StringComparison.Ordinal);
        Assert.Contains("disattivato", pagina.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Crea_un_lettore_che_al_primo_accesso_cambia_password()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var admin = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var crea = await admin.PostAsync("/utenti?handler=crea", ("Utente", "lbianchi"), ("Ruolo", Roles.Lettore), ("PasswordIniziale", "password-iniziale"));

        Assert.Equal(HttpStatusCode.Redirect, crea.Stato);
        Assert.Contains("Utente lbianchi creato", Testo(await admin.GetAsync("/utenti")), StringComparison.Ordinal);
        using var nuovo = new Browser(app);
        await nuovo.AccediAsync("lbianchi", "password-iniziale");
        Assert.Equal("/password", (await nuovo.GetAsync("/")).Destinazione);
    }

    [Fact]
    public async Task Un_nome_gia_usato_mostra_l_errore_e_conserva_i_valori()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var admin = await Utenti.BrowserConAsync(app, Roles.Amministratore);

        var pagina = await admin.PostAsync("/utenti?handler=crea", ("Utente", "MARIO"), ("Ruolo", Roles.Lettore), ("PasswordIniziale", "password-iniziale"));

        Assert.Equal(HttpStatusCode.OK, pagina.Stato);
        Assert.Contains("è già usato", Testo(pagina), StringComparison.Ordinal);
        Assert.Contains("value=\"MARIO\"", pagina.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cambia_ruolo_disattiva_e_riattiva()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var admin = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        var luca = await Utenti.CreaAsync(app, "lbianchi", Roles.Lettore);

        await admin.PostAsync("/utenti?handler=ruolo", ("Id", Id(luca.Id)), ("Ruolo", Roles.Amministratore));
        Assert.Equal(Roles.Amministratore, (await Utenti.LeggiAsync(app, "lbianchi")).Ruolo);

        await admin.PostAsync("/utenti?handler=attivo", ("Id", Id(luca.Id)), ("Attivo", "false"));
        Assert.False((await Utenti.LeggiAsync(app, "lbianchi")).Attivo);

        await admin.PostAsync("/utenti?handler=attivo", ("Id", Id(luca.Id)), ("Attivo", "true"));
        Assert.True((await Utenti.LeggiAsync(app, "lbianchi")).Attivo);
    }

    [Fact]
    public async Task La_reimpostazione_della_password_sblocca_e_obbliga_al_cambio()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var admin = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        var luca = await Utenti.CreaAsync(app, "lbianchi", Roles.Lettore);
        await Utenti.ModificaAsync(app, "lbianchi", u => u.BloccatoFinoAl = app.Time.GetUtcNow().UtcDateTime.AddMinutes(10));

        var reimposta = await admin.PostAsync("/utenti?handler=reimposta", ("Id", Id(luca.Id)), ("NuovaPassword", "password-nuova-1"));

        Assert.Equal(HttpStatusCode.Redirect, reimposta.Stato);
        using var browser = new Browser(app);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.AccediAsync("lbianchi", "password-nuova-1")).Stato);
        Assert.Equal("/password", (await browser.GetAsync("/")).Destinazione);
    }

    [Fact]
    public async Task L_ultimo_amministratore_non_diventa_lettore_e_non_si_disattiva()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var admin = await Utenti.BrowserConAsync(app, Roles.Amministratore);
        var mario = await Utenti.LeggiAsync(app, "mario");

        var ruolo = await admin.PostAsync("/utenti?handler=ruolo", ("Id", Id(mario.Id)), ("Ruolo", Roles.Lettore));
        var attivo = await admin.PostAsync("/utenti?handler=attivo", ("Id", Id(mario.Id)), ("Attivo", "false"));

        Assert.Contains("ultimo amministratore attivo", Testo(ruolo), StringComparison.Ordinal);
        Assert.Contains("proprio utente", Testo(attivo), StringComparison.Ordinal);
        Assert.Equal((Roles.Amministratore, true), ((await Utenti.LeggiAsync(app, "mario")).Ruolo, (await Utenti.LeggiAsync(app, "mario")).Attivo));
    }
}
