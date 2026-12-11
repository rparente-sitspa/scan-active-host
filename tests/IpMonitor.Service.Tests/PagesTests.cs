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
}
