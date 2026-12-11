using System.Net;
using System.Text.RegularExpressions;
using IpMonitor.Core.Data;
using IpMonitor.Core.Users;
using Microsoft.AspNetCore.Mvc.Testing;

namespace IpMonitor.Service.Tests;

/// <summary>Una risposta già letta: stato, HTML e destinazione dell'eventuale redirect.</summary>
public sealed record Pagina(HttpStatusCode Stato, string Html, string? Destinazione, HttpResponseMessage Risposta);

/// <summary>Un browser senza redirect automatici, con i cookie e il token antifalsificazione dei moduli.</summary>
public sealed partial class Browser : IDisposable
{
    private readonly HttpClient _client;

    public Browser(IpMonitorFactory app)
    {
        ArgumentNullException.ThrowIfNull(app);
        _client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
    }

    public async Task<Pagina> GetAsync(string indirizzo)
    {
        var risposta = await _client.GetAsync(new Uri(indirizzo, UriKind.Relative), TestContext.Current.CancellationToken);
        return await LeggiAsync(risposta);
    }

    /// <summary>Apre <paramref name="paginaDelModulo"/>, ne prende il token e invia i campi in POST.</summary>
    public async Task<Pagina> PostAsync(string paginaDelModulo, IEnumerable<KeyValuePair<string, string>> campi, string? azione = null, bool conToken = true)
    {
        var valori = campi.ToList();
        if (conToken)
        {
            var modulo = await GetAsync(paginaDelModulo);
            var token = Token().Match(modulo.Html);
            Assert.True(token.Success, $"Nessun token antifalsificazione in {paginaDelModulo}");
            valori.Add(new("__RequestVerificationToken", WebUtility.HtmlDecode(token.Groups[1].Value)));
        }

        using var contenuto = new FormUrlEncodedContent(valori);
        var risposta = await _client.PostAsync(new Uri(azione ?? paginaDelModulo, UriKind.Relative), contenuto, TestContext.Current.CancellationToken);
        return await LeggiAsync(risposta);
    }

    public Task<Pagina> PostAsync(string paginaDelModulo, params (string Nome, string Valore)[] campi) =>
        PostAsync(paginaDelModulo, campi.Select(c => new KeyValuePair<string, string>(c.Nome, c.Valore)));

    public Task<Pagina> AccediAsync(string utente, string password, string indirizzo = "/accesso") =>
        PostAsync(indirizzo, ("Utente", utente), ("Password", password));

    public void Dispose() => _client.Dispose();

    private static async Task<Pagina> LeggiAsync(HttpResponseMessage risposta)
    {
        var html = await risposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return new Pagina(risposta.StatusCode, html, risposta.Headers.Location?.OriginalString, risposta);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}

/// <summary>Utenti di prova scritti direttamente nel database del sito.</summary>
public static class Utenti
{
    public const string Password = "password-di-prova";

    private static readonly PasswordHasher s_hasher = new(new PasswordHashingOptions { Iterations = 1_000 });

    public static async Task<User> CreaAsync(IpMonitorFactory app, string nome, string ruolo, bool deveCambiare = false, string password = Password)
    {
        ArgumentNullException.ThrowIfNull(app);
        await using var db = app.CreateContext();
        var user = new User
        {
            Utente = nome,
            UtenteNormalizzato = nome.ToLowerInvariant(),
            HashPassword = s_hasher.Hash(password),
            Ruolo = ruolo,
            DeveCambiarePassword = deveCambiare,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatoIl = app.Time.GetUtcNow().UtcDateTime,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return user;
    }

    /// <summary>Un browser già autenticato con un nuovo utente del ruolo indicato.</summary>
    public static async Task<Browser> BrowserConAsync(IpMonitorFactory app, string ruolo, string nome = "mario")
    {
        await CreaAsync(app, nome, ruolo);
        var browser = new Browser(app);
        var login = await browser.AccediAsync(nome, Password);
        Assert.Equal(HttpStatusCode.Redirect, login.Stato);
        return browser;
    }

    public static async Task<User> LeggiAsync(IpMonitorFactory app, string nome)
    {
        ArgumentNullException.ThrowIfNull(app);
        await using var db = app.CreateContext();
        return db.Users.Single(u => u.UtenteNormalizzato == nome);
    }

    public static async Task ModificaAsync(IpMonitorFactory app, string nome, Action<User> modifica)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(modifica);
        await using var db = app.CreateContext();
        modifica(db.Users.Single(u => u.UtenteNormalizzato == nome));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
