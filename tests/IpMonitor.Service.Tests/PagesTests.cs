using System.Net;

namespace IpMonitor.Service.Tests;

public class PagesTests
{
    [Fact]
    public async Task La_pagina_di_login_mostra_il_modulo()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var client = app.CreateClient();

        using var risposta = await client.GetAsync(new Uri("/accesso", UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await risposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Contains("<form", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Utente\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Password\"", html, StringComparison.Ordinal);
        Assert.Contains("/css/site.css", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Il_foglio_di_stile_si_carica_senza_login()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var client = app.CreateClient();

        using var risposta = await client.GetAsync(new Uri("/css/site.css", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
    }

    [Fact]
    public async Task Una_pagina_inesistente_risponde_non_trovato()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var client = app.CreateClient();

        using var risposta = await client.GetAsync(new Uri("/errore/404", UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await risposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Contains("non trovat", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Le_lettere_accentate_non_diventano_entita()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        var uffici = await Dati.ReteAsync(app, "Uffici", "10.100.2.0/24");
        using var browser = await Utenti.BrowserConAsync(app, IpMonitor.Core.Users.Roles.Lettore);

        // I titoli dei conteggi sono stringhe C# codificate da Razor: devono restare leggibili nel sorgente.
        var html = (await browser.GetAsync($"/reti/{uffici}")).Html;

        Assert.Contains("Non visti da più di 30 giorni", html, StringComparison.Ordinal);
        Assert.DoesNotContain("&#xF9;", html, StringComparison.Ordinal);
    }
}
