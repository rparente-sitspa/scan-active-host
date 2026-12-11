using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;
using IpMonitor.Core.Metrics;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Settings;
using IpMonitor.Core.Web;
using Microsoft.Extensions.Time.Testing;

namespace IpMonitor.Core.Tests.Inventory;

/// <summary>Reti, IP, presenza e stati scritti nel database, con l'orologio fermo al 10/12/2026 12:00 UTC.</summary>
internal sealed class Scenario : IAsyncDisposable
{
    public static readonly TimeZoneInfo Fuso = TimeZoneInfo.CreateCustomTimeZone("Test+1", TimeSpan.FromHours(1), "Test+1", "Test+1");

    public static readonly DateTimeOffset Adesso = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    public static readonly DateOnly Oggi = new(2026, 12, 10);

    private Scenario(TestDatabase database)
    {
        Database = database;
    }

    public TestDatabase Database { get; }

    public FakeTimeProvider Time { get; } = new(Adesso);

    public static async Task<Scenario> CreateAsync() => new(await TestDatabase.CreateAsync());

    public async Task<int> ReteAsync(string nome, string cidr, bool attiva = true, int? finestraGiorni = null, NetworkParameters? parametri = null)
    {
        await using var db = Database.CreateContext();
        var rete = new Network { Nome = nome, Cidr = cidr, Attiva = attiva, CreataIl = Adesso.UtcDateTime.AddDays(-200) };
        (parametri ?? NetworkParameters.None).WriteTo(rete);
        rete.FinestraMetricheGiorni ??= finestraGiorni;
        db.Networks.Add(rete);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return rete.Id;
    }

    /// <summary>Un IP visto l'ultima volta <paramref name="vistoGiorniFa"/> giorni fa alle 12:00 UTC, o mai visto.</summary>
    public async Task<int> IpAsync(
        int reteId,
        string indirizzo,
        int? vistoGiorniFa,
        string? nome = null,
        string? mac = null,
        IEnumerable<(int GiorniFa, int Scansioni, int Risposte)>? presenza = null,
        IpState? stato = null,
        string? nomeImpostato = null)
    {
        await using var db = Database.CreateContext();
        DateTime? visto = vistoGiorniFa is { } g ? Adesso.UtcDateTime.AddDays(-g) : null;
        var ip = new IpAddress
        {
            NetworkId = reteId,
            Indirizzo = indirizzo,
            IndirizzoNum = Ipv4.Parse(indirizzo),
            PrimoVisto = visto?.AddDays(-100),
            UltimoVisto = visto,
            UltimoRttMs = visto is null ? null : 1.5,
            HostnameCorrente = nome,
            Mac = mac,
            MacVistoIl = mac is null ? null : visto,
        };
        db.IpAddresses.Add(ip);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        foreach (var (giorniFa, scansioni, risposte) in presenza ?? [])
        {
            db.DailyPresence.Add(new DailyPresence { IpId = ip.Id, Data = Oggi.AddDays(-giorniFa), Scansioni = scansioni, Risposte = risposte });
        }

        if (stato is not null || nomeImpostato is not null)
        {
            db.IpStatuses.Add(new IpStatus { IpId = ip.Id, Stato = stato, Nome = nomeImpostato, ModificatoDa = "test", ModificatoIl = Adesso.UtcDateTime });
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return ip.Id;
    }

    /// <summary>Presenza in <paramref name="giorniPresenti"/> dei 30 giorni scansionati, 24 scansioni al giorno.</summary>
    public static IEnumerable<(int, int, int)> Presenza(int giorniPresenti, int risposteAlGiorno = 24) =>
        Enumerable.Range(0, 30).Select(g => (g, 24, g < giorniPresenti ? risposteAlGiorno : 0));

    public IpListService Elenco(IpMonitorDbContext db) =>
        new(db, new MetricsService(db, Time, Fuso), new SettingsService(db));

    public IpDetailService Dettaglio(IpMonitorDbContext db) =>
        new(db, Elenco(db), new IpStatusService(db, Time), new ServerTime(Fuso, Time));

    /// <summary>Orari delle pagine con l'orologio fermo dello scenario.</summary>
    public static ServerTime OraFerma => new(Fuso, new FakeTimeProvider(Adesso));

    public async Task<IpListResult> CaricaAsync(string query = "")
    {
        await using var db = Database.CreateContext();
        return await Elenco(db).LoadAsync(Filtro(query), TestContext.Current.CancellationToken);
    }

    public async Task<List<string>> IndirizziAsync(string query) =>
        [.. (await CaricaAsync(query)).Rows.Select(r => r.Indirizzo)];

    public static IpListFilter Filtro(string query) =>
        IpListFilter.Parse(query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .Select(p => new KeyValuePair<string, string?>(p[0], p.Length > 1 ? Uri.UnescapeDataString(p[1]) : null)));

    public ValueTask DisposeAsync() => Database.DisposeAsync();
}
