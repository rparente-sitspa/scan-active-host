using System.Data.Common;
using IpMonitor.Core.Data;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Scanning;
using IpMonitor.Core.Tests.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace IpMonitor.Core.Tests.Scanning;

/// <summary>Eliminazione di un ciclo con il ricalcolo dei dati degli IP (spec storico-ip e amministrazione).</summary>
public sealed class ScanRunDeletionTests : IAsyncLifetime
{
    // Scenario: 10/12/2026 12:00 UTC, fuso +1. I cicli di oggi sono alle 09:00 e alle 10:00 ora del server.
    private static readonly DateTime s_ore9 = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime s_ore10 = new(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc);

    private readonly FakeScanControl _scansioni = new();
    private Scenario _s = null!;
    private int _rete;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _s = await Scenario.CreateAsync();
        _rete = await _s.ReteAsync("Uffici", "10.0.0.0/24");
    }

    public ValueTask DisposeAsync() => _s.DisposeAsync();

    private async Task<int> IpAsync(string indirizzo, string? nome = null, string? mac = null)
    {
        await using var db = _s.Database.CreateContext();
        var ip = new IpAddress { NetworkId = _rete, Indirizzo = indirizzo, IndirizzoNum = Ipv4.Parse(indirizzo), HostnameCorrente = nome, Mac = mac };
        db.IpAddresses.Add(ip);
        if (nome is not null)
        {
            await db.SaveChangesAsync(Ct);
            db.HostnameHistory.Add(new HostnameHistory { IpId = ip.Id, Hostname = nome, VistoDal = s_ore10 });
        }

        await db.SaveChangesAsync(Ct);
        return ip.Id;
    }

    /// <summary>Registra un ciclo come farebbe la scansione: campioni, presenza del giorno e stato corrente degli IP.</summary>
    private async Task<int> CicloAsync(DateTime inizio, params (int IpId, bool Riuscito, double? Rtt)[] campioni)
    {
        await using var db = _s.Database.CreateContext();
        var ciclo = new ScanRun { Inizio = inizio, Fine = inizio.AddMinutes(2), Esito = ScanOutcome.Ok, IpControllati = campioni.Length };
        db.ScanRuns.Add(ciclo);
        await db.SaveChangesAsync(Ct);
        db.ScanRunNetworks.Add(new ScanRunNetwork { ScanRunId = ciclo.Id, NetworkId = _rete });

        var giorno = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(inizio, Scenario.Fuso));
        foreach (var (ipId, riuscito, rtt) in campioni)
        {
            db.PingSamples.Add(new PingSample { ScanRunId = ciclo.Id, IpId = ipId, Riuscito = riuscito, RttMs = rtt });
            var presenza = await db.DailyPresence.FindAsync([ipId, giorno], Ct);
            if (presenza is null)
            {
                presenza = new DailyPresence { IpId = ipId, Data = giorno };
                db.DailyPresence.Add(presenza);
            }

            presenza.Scansioni++;
            presenza.Risposte += riuscito ? 1 : 0;

            if (riuscito)
            {
                var ip = await db.IpAddresses.SingleAsync(i => i.Id == ipId, Ct);
                ip.PrimoVisto ??= inizio;
                ip.UltimoVisto = inizio;
                ip.UltimoRttMs = rtt;
            }
        }

        await db.SaveChangesAsync(Ct);
        return ciclo.Id;
    }

    private async Task<ScanDeleteResult> EliminaAsync(int ciclo, params IInterceptor[] intercettori)
    {
        await using var db = _s.Database.CreateContext(intercettori);
        return await ScanHistoryServiceTests.Servizio(_s, db, _scansioni).DeleteAsync(ciclo, "admin", Ct);
    }

    private async Task<IpAddress> LeggiIpAsync(int id)
    {
        await using var db = _s.Database.CreateContext();
        return await db.IpAddresses.SingleAsync(i => i.Id == id, Ct);
    }

    private async Task<(int Scansioni, int Risposte)?> PresenzaAsync(int ipId, DateOnly giorno)
    {
        await using var db = _s.Database.CreateContext();
        var riga = await db.DailyPresence.SingleOrDefaultAsync(d => d.IpId == ipId && d.Data == giorno, Ct);
        return riga is null ? null : (riga.Scansioni, riga.Risposte);
    }

    private async Task<(int Cicli, int Campioni, int Reti, int Presenze)> ConteggiAsync()
    {
        await using var db = _s.Database.CreateContext();
        return (await db.ScanRuns.CountAsync(Ct), await db.PingSamples.CountAsync(Ct), await db.ScanRunNetworks.CountAsync(Ct), await db.DailyPresence.SumAsync(d => d.Scansioni, Ct));
    }

    [Fact]
    public async Task L_eliminazione_toglie_ciclo_campioni_e_reti_registrate()
    {
        var ip = await IpAsync("10.0.0.1");
        await CicloAsync(s_ore9, (ip, true, 3));
        var ciclo = await CicloAsync(s_ore10, (ip, true, 7));

        Assert.Equal(ScanDeleteResult.Deleted, await EliminaAsync(ciclo));

        Assert.Equal((1, 1, 1, 1), await ConteggiAsync());
    }

    [Fact]
    public async Task L_ultimo_collegamento_e_l_rtt_tornano_al_ciclo_precedente()
    {
        var ip = await IpAsync("10.0.0.1");
        await CicloAsync(s_ore9, (ip, true, 3));
        var ciclo = await CicloAsync(s_ore10, (ip, true, 7));

        await EliminaAsync(ciclo);

        var dopo = await LeggiIpAsync(ip);
        Assert.Equal((s_ore9, 3, s_ore9), (dopo.UltimoVisto, dopo.UltimoRttMs, dopo.PrimoVisto));
    }

    [Fact]
    public async Task La_presenza_del_giorno_perde_una_scansione_e_una_risposta()
    {
        var ip = await IpAsync("10.0.0.1");
        var spento = await IpAsync("10.0.0.2");
        await using (var db = _s.Database.CreateContext())
        {
            db.DailyPresence.Add(new DailyPresence { IpId = ip, Data = Scenario.Oggi, Scansioni = 22, Risposte = 7 });
            await db.SaveChangesAsync(Ct);
        }

        await CicloAsync(s_ore9, (ip, true, 3));
        var ciclo = await CicloAsync(s_ore10, (ip, true, 7), (spento, false, null));
        Assert.Equal((24, 9), await PresenzaAsync(ip, Scenario.Oggi));

        await EliminaAsync(ciclo);

        Assert.Equal((23, 8), await PresenzaAsync(ip, Scenario.Oggi));
        Assert.Null(await PresenzaAsync(spento, Scenario.Oggi)); // la riga rimasta a zero scansioni non resta
    }

    [Fact]
    public async Task Un_ip_con_una_sola_risposta_torna_mai_visto()
    {
        var ip = await IpAsync("10.0.0.1");
        await CicloAsync(s_ore9, (ip, false, null));
        var ciclo = await CicloAsync(s_ore10, (ip, true, 7));

        await EliminaAsync(ciclo);

        var dopo = await LeggiIpAsync(ip);
        Assert.Equal((null, null, null), (dopo.PrimoVisto, dopo.UltimoVisto, dopo.UltimoRttMs));
        Assert.Equal((1, 0), await PresenzaAsync(ip, Scenario.Oggi));
    }

    [Fact]
    public async Task Una_risposta_precedente_fuori_conservazione_si_ricava_dalla_presenza()
    {
        var ip = await IpAsync("10.0.0.1");
        var giorno200 = Scenario.Oggi.AddDays(-200);
        await using (var db = _s.Database.CreateContext())
        {
            // I campioni di 200 giorni fa sono già stati cancellati: restano la presenza e il primo collegamento.
            db.DailyPresence.Add(new DailyPresence { IpId = ip, Data = giorno200, Scansioni = 24, Risposte = 3 });
            (await db.IpAddresses.SingleAsync(i => i.Id == ip, Ct)).PrimoVisto = s_ore9.AddDays(-200);
            await db.SaveChangesAsync(Ct);
        }

        var ciclo = await CicloAsync(s_ore10, (ip, true, 7));

        await EliminaAsync(ciclo);

        var dopo = await LeggiIpAsync(ip);
        var mezzanotte = TimeZoneInfo.ConvertTimeToUtc(giorno200.ToDateTime(TimeOnly.MinValue), Scenario.Fuso);
        Assert.Equal((mezzanotte, null, s_ore9.AddDays(-200)), (dopo.UltimoVisto, dopo.UltimoRttMs, dopo.PrimoVisto));
    }

    [Fact]
    public async Task Il_primo_collegamento_passa_al_ciclo_successivo()
    {
        var ip = await IpAsync("10.0.0.1");
        var ciclo = await CicloAsync(s_ore9, (ip, true, 3));
        await CicloAsync(s_ore10, (ip, true, 7));

        await EliminaAsync(ciclo);

        var dopo = await LeggiIpAsync(ip);
        Assert.Equal((s_ore10, s_ore10, 7), (dopo.PrimoVisto, dopo.UltimoVisto, dopo.UltimoRttMs));
    }

    [Fact]
    public async Task Nome_dns_storico_dei_nomi_e_mac_restano_invariati()
    {
        var ip = await IpAsync("10.0.0.1", nome: "pc-rossi.sit.local", mac: "AA-BB-CC-DD-EE-FF");
        var ciclo = await CicloAsync(s_ore10, (ip, true, 7));

        await EliminaAsync(ciclo);

        var dopo = await LeggiIpAsync(ip);
        Assert.Equal(("pc-rossi.sit.local", "AA-BB-CC-DD-EE-FF"), (dopo.HostnameCorrente, dopo.Mac));
        await using var db = _s.Database.CreateContext();
        Assert.Equal(1, await db.HostnameHistory.CountAsync(h => h.IpId == ip, Ct));
    }

    [Fact]
    public async Task Rifiuta_mentre_un_ciclo_e_in_corso_senza_toccare_nulla()
    {
        var ip = await IpAsync("10.0.0.1");
        var ciclo = await CicloAsync(s_ore10, (ip, true, 7));
        _scansioni.IsRunning = true;

        Assert.Equal(ScanDeleteResult.ScanRunning, await EliminaAsync(ciclo));

        Assert.Equal((1, 1, 1, 1), await ConteggiAsync());
        Assert.Equal(s_ore10, (await LeggiIpAsync(ip)).UltimoVisto);
    }

    [Fact]
    public async Task Rifiuta_un_ciclo_non_concluso()
    {
        await using (var db = _s.Database.CreateContext())
        {
            db.ScanRuns.Add(new ScanRun { Inizio = s_ore10 });
            await db.SaveChangesAsync(Ct);
        }

        Assert.Equal(ScanDeleteResult.ScanRunning, await EliminaAsync(1));
        Assert.Equal(1, (await ConteggiAsync()).Cicli);
    }

    [Fact]
    public async Task Rifiuta_un_ciclo_oltre_la_conservazione()
    {
        var ciclo = await CicloAsync(s_ore10.AddDays(-200));

        Assert.Equal(ScanDeleteResult.Expired, await EliminaAsync(ciclo));
        Assert.Equal(1, (await ConteggiAsync()).Cicli);
    }

    [Fact]
    public async Task Rifiuta_un_ciclo_oltre_la_conservazione_della_sua_rete()
    {
        await using (var db = _s.Database.CreateContext())
        {
            (await db.Networks.SingleAsync(n => n.Id == _rete, Ct)).ConservazioneGiorni = 30;
            await db.SaveChangesAsync(Ct);
        }

        var ciclo = await CicloAsync(s_ore10.AddDays(-40));

        Assert.Equal(ScanDeleteResult.Expired, await EliminaAsync(ciclo));
    }

    [Fact]
    public async Task Un_ciclo_inesistente_non_viene_trovato()
    {
        Assert.Equal(ScanDeleteResult.NotFound, await EliminaAsync(42));
    }

    [Fact]
    public async Task Un_errore_a_meta_lascia_tutto_com_era()
    {
        var ip = await IpAsync("10.0.0.1");
        await CicloAsync(s_ore9, (ip, true, 3));
        var ciclo = await CicloAsync(s_ore10, (ip, true, 7));
        var prima = await ConteggiAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => EliminaAsync(ciclo, new GuastoSuiCicli()));

        Assert.Equal(prima, await ConteggiAsync());
        Assert.Equal((2, 2), await PresenzaAsync(ip, Scenario.Oggi));
        Assert.Equal((s_ore10, 7), ((await LeggiIpAsync(ip)).UltimoVisto, (await LeggiIpAsync(ip)).UltimoRttMs));
    }

    /// <summary>Fa fallire la cancellazione della riga del ciclo, dopo che presenza e campioni sono già stati toccati.</summary>
    private sealed class GuastoSuiCicli : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            command.CommandText.Contains("DELETE FROM \"scan_runs\"", StringComparison.Ordinal)
                ? throw new InvalidOperationException("Guasto simulato")
                : base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }
}
