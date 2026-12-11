using IpMonitor.Core.Data;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Probing;
using IpMonitor.Core.Scanning;
using IpMonitor.Core.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace IpMonitor.Core.Tests.Scanning;

public sealed class ScanCycleTests : IAsyncLifetime
{
    // Fuso fisso a UTC+1, per non dipendere dalla macchina che esegue i test
    private static readonly TimeZoneInfo s_fuso = TimeZoneInfo.CreateCustomTimeZone("Test+1", TimeSpan.FromHours(1), "Test+1", "Test+1");

    // Parte da inizio anno: FakeTimeProvider non può tornare indietro, e alcuni test simulano mesi di cicli
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly FakePinger _pinger = new();
    private readonly FakeDns _dns = new();
    private readonly FakeArp _arp = new();
    private readonly FakeInterfaces _interfacce = new();
    private TestDatabase _database = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Ora UTC del 12/2026: giorno e ora.</summary>
    private static DateTimeOffset Ora(int giorno, int ora, int minuto = 0) => new(2026, 12, giorno, ora, minuto, 0, TimeSpan.Zero);

    public async ValueTask InitializeAsync() => _database = await TestDatabase.CreateAsync();

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    private async Task<Network> AggiungiReteAsync(string nome, string cidr, NetworkParameters? parametri = null)
    {
        await using var db = _database.CreateContext();
        return await new NetworkService(db, _time).AddAsync(nome, cidr, null, parametri ?? NetworkParameters.None, Ct);
    }

    private async Task<ScanRun> ScansionaAsync(DateTimeOffset? quando = null, IReadOnlyCollection<int>? reti = null)
    {
        if (quando is { } q)
        {
            _time.SetUtcNow(q);
        }

        await using var db = _database.CreateContext();
        var ciclo = new ScanCycle(db, _pinger, _dns, _arp, _interfacce, _time, s_fuso, NullLogger<ScanCycle>.Instance);
        return await ciclo.RunAsync(reti, Ct);
    }

    private async Task<IpAddress> IpAsync(string indirizzo)
    {
        await using var db = _database.CreateContext();
        return await db.IpAddresses.SingleAsync(i => i.Indirizzo == indirizzo, Ct);
    }

    private async Task<T> ConDbAsync<T>(Func<IpMonitorDbContext, Task<T>> query)
    {
        await using var db = _database.CreateContext();
        return await query(db);
    }

    // --- Indirizzi scansionati e creazione degli IP (spec scansione)

    [Fact]
    public async Task Prima_scansione_crea_un_record_per_ogni_host()
    {
        await AggiungiReteAsync("Uffici", "10.100.5.0/24");
        for (var i = 1; i <= 12; i++)
        {
            _pinger.Rispondono[$"10.100.5.{i}"] = 2;
        }

        await ScansionaAsync();

        var ip = await ConDbAsync(db => db.IpAddresses.ToListAsync(Ct));
        Assert.Equal(254, ip.Count);
        Assert.Equal(242, ip.Count(i => i.PrimoVisto is null));
        Assert.Equal("10.100.5.1", ip.MinBy(i => i.IndirizzoNum)!.Indirizzo);
        Assert.Equal("10.100.5.254", ip.MaxBy(i => i.IndirizzoNum)!.Indirizzo);
    }

    [Fact]
    public async Task La_seconda_scansione_non_crea_duplicati()
    {
        await AggiungiReteAsync("Uffici", "10.100.5.0/24");

        await ScansionaAsync(Ora(10, 9));
        await ScansionaAsync(Ora(10, 10));

        Assert.Equal(254, await ConDbAsync(db => db.IpAddresses.CountAsync(Ct)));
        Assert.Equal(508, await ConDbAsync(db => db.PingSamples.CountAsync(Ct)));
    }

    [Fact]
    public async Task Le_reti_disattivate_non_vengono_scansionate_e_la_riattivazione_non_crea_duplicati()
    {
        var ospiti = await AggiungiReteAsync("Ospiti", "10.100.9.0/30");
        await ScansionaAsync(Ora(10, 9));
        var idPrima = (await IpAsync("10.100.9.1")).Id;

        await using (var db = _database.CreateContext())
        {
            await new NetworkService(db, _time).SetActiveAsync(ospiti.Id, false, Ct);
        }

        var ciclo = await ScansionaAsync(Ora(10, 10));
        Assert.Equal(0, ciclo.IpControllati);

        await using (var db = _database.CreateContext())
        {
            await new NetworkService(db, _time).SetActiveAsync(ospiti.Id, true, Ct);
        }

        await ScansionaAsync(Ora(10, 11));
        Assert.Equal(2, await ConDbAsync(db => db.IpAddresses.CountAsync(Ct)));
        Assert.Equal(idPrima, (await IpAsync("10.100.9.1")).Id);
    }

    private async Task<int[]> RetiDelCicloAsync(int ciclo) =>
        await ConDbAsync(db => db.ScanRunNetworks.Where(r => r.ScanRunId == ciclo).OrderBy(r => r.NetworkId).Select(r => r.NetworkId).ToArrayAsync(Ct));

    [Fact]
    public async Task Il_ciclo_completo_registra_tutte_le_reti_attive()
    {
        var uffici = await AggiungiReteAsync("Uffici", "10.100.2.0/30");
        var server = await AggiungiReteAsync("Server", "10.100.3.0/30");
        var ospiti = await AggiungiReteAsync("Ospiti", "10.100.9.0/30");
        await using (var db = _database.CreateContext())
        {
            await new NetworkService(db, _time).SetActiveAsync(ospiti.Id, false, Ct);
        }

        var ciclo = await ScansionaAsync(Ora(10, 9));

        Assert.Equal(4, ciclo.IpControllati);
        Assert.Equal([uffici.Id, server.Id], await RetiDelCicloAsync(ciclo.Id));
    }

    [Fact]
    public async Task Il_ciclo_su_reti_scelte_scansiona_solo_quelle()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.0/24");
        var server = await AggiungiReteAsync("Server", "10.100.3.0/24");

        var ciclo = await ScansionaAsync(Ora(10, 9), [server.Id]);

        Assert.Equal(254, ciclo.IpControllati);
        Assert.Equal(254, _pinger.Chiamate);
        var campionati = await ConDbAsync(db => db.PingSamples.Where(p => p.ScanRunId == ciclo.Id)
            .Select(p => db.IpAddresses.Single(i => i.Id == p.IpId).NetworkId).Distinct().ToListAsync(Ct));
        Assert.Equal([server.Id], campionati);
        Assert.Equal([server.Id], await RetiDelCicloAsync(ciclo.Id));
    }

    [Fact]
    public async Task Una_rete_scelta_ma_disattivata_prima_dell_avvio_resta_esclusa()
    {
        var uffici = await AggiungiReteAsync("Uffici", "10.100.2.0/30");
        var magazzino = await AggiungiReteAsync("Magazzino", "10.100.4.0/30");
        await using (var db = _database.CreateContext())
        {
            await new NetworkService(db, _time).SetActiveAsync(magazzino.Id, false, Ct);
        }

        var ciclo = await ScansionaAsync(Ora(10, 9), [uffici.Id, magazzino.Id]);

        Assert.Equal(2, ciclo.IpControllati);
        Assert.Equal([uffici.Id], await RetiDelCicloAsync(ciclo.Id));
    }

    // --- Parametri per rete (spec scansione e storico-ip, design D21)

    [Fact]
    public async Task Ogni_rete_usa_i_suoi_ping_contemporanei_e_le_reti_vanno_una_alla_volta()
    {
        await using (var db = _database.CreateContext())
        {
            await new SettingsService(db).SaveAsync(new ScanSettings { Parallelism = 8 }, Ct);
        }

        await AggiungiReteAsync("Uffici", "10.100.2.0/27");
        await AggiungiReteAsync("Ospiti", "10.100.9.0/27", new NetworkParameters { Parallelism = 2 });

        await ScansionaAsync();

        var uffici = _pinger.Ping.Where(p => p.Indirizzo.StartsWith("10.100.2.", StringComparison.Ordinal)).ToList();
        var ospiti = _pinger.Ping.Where(p => p.Indirizzo.StartsWith("10.100.9.", StringComparison.Ordinal)).ToList();
        Assert.Equal((30, 30), (uffici.Count, ospiti.Count));
        Assert.InRange(uffici.Max(p => p.Contemporanei), 3, 8);
        Assert.InRange(ospiti.Max(p => p.Contemporanei), 1, 2);
        Assert.True(uffici.Max(p => p.Fine) < ospiti.Min(p => p.Inizio), "Le reti si scansionano una alla volta, in ordine di id");
    }

    [Fact]
    public async Task Timeout_tentativi_e_server_dns_sono_quelli_della_rete()
    {
        await using (var db = _database.CreateContext())
        {
            await new SettingsService(db).SaveAsync(new ScanSettings { TimeoutMs = 1000, Attempts = 2, DnsServer = "10.100.1.10" }, Ct);
        }

        await AggiungiReteAsync("Uffici", "10.100.2.0/30");
        await AggiungiReteAsync("Remota", "10.100.3.0/30", new NetworkParameters { TimeoutMs = 3000, Attempts = 4, DnsServer = "10.100.9.10" });

        await ScansionaAsync();

        Assert.All(_pinger.Ping.Where(p => p.Indirizzo.StartsWith("10.100.2.", StringComparison.Ordinal)), p => Assert.Equal((1000, 2), (p.Timeout, p.Tentativi)));
        Assert.All(_pinger.Ping.Where(p => p.Indirizzo.StartsWith("10.100.3.", StringComparison.Ordinal)), p => Assert.Equal((3000, 4), (p.Timeout, p.Tentativi)));
        Assert.Equal(("10.100.1.10", "10.100.9.10"), (_dns.ServerPerIndirizzo["10.100.2.1"], _dns.ServerPerIndirizzo["10.100.3.1"]));
    }

    [Fact]
    public async Task La_pulizia_usa_la_conservazione_di_ogni_rete()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.0/30");
        await AggiungiReteAsync("Ospiti", "10.100.9.0/30", new NetworkParameters { RetentionDays = 30 });

        await ScansionaAsync(new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero)); // 70 giorni prima del secondo ciclo
        await ScansionaAsync(Ora(10, 9));

        var rimasti = await ConDbAsync(db => db.PingSamples
            .Join(db.IpAddresses, p => p.IpId, i => i.Id, (p, i) => new { p.ScanRunId, i.Indirizzo })
            .ToListAsync(Ct));
        Assert.Equal(2, rimasti.Count(r => r.Indirizzo.StartsWith("10.100.9.", StringComparison.Ordinal)));
        Assert.Equal(4, rimasti.Count(r => r.Indirizzo.StartsWith("10.100.2.", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Gli_ip_fuori_dal_cidr_ristretto_restano_ma_non_vengono_scansionati()
    {
        var rete = await AggiungiReteAsync("Uffici", "10.100.2.0/29");
        await ScansionaAsync(Ora(10, 9));
        await using (var db = _database.CreateContext())
        {
            await new NetworkService(db, _time).UpdateAsync(rete.Id, "Uffici", "10.100.2.0/30", null, Ct);
        }

        var ciclo = await ScansionaAsync(Ora(10, 10));

        Assert.Equal(2, ciclo.IpControllati);
        Assert.Equal(6, await ConDbAsync(db => db.IpAddresses.CountAsync(Ct)));
    }

    [Fact]
    public async Task Un_ip_coperto_da_un_altra_rete_passa_a_quella_rete_con_il_suo_storico()
    {
        var vecchia = await AggiungiReteAsync("Vecchia", "10.100.2.0/29");
        _pinger.Rispondono["10.100.2.5"] = 1;
        await ScansionaAsync(Ora(10, 9));
        await using (var db = _database.CreateContext())
        {
            await new NetworkService(db, _time).UpdateAsync(vecchia.Id, "Vecchia", "10.100.2.0/30", null, Ct);
        }

        var nuova = await AggiungiReteAsync("Nuova", "10.100.2.4/30");
        await ScansionaAsync(Ora(10, 10));

        var ip = await IpAsync("10.100.2.5");
        Assert.Equal(nuova.Id, ip.NetworkId);
        Assert.Equal(Ora(10, 9).UtcDateTime, ip.PrimoVisto);
        Assert.Equal(1, await ConDbAsync(db => db.IpAddresses.CountAsync(i => i.Indirizzo == "10.100.2.5", Ct)));
    }

    // --- Ping (spec scansione)

    [Fact]
    public async Task Il_parallelismo_non_viene_mai_superato()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.0/24");
        await using (var db = _database.CreateContext())
        {
            await new SettingsService(db).SaveAsync(new ScanSettings { Parallelism = 8 }, Ct);
        }

        await ScansionaAsync();

        Assert.Equal(254, _pinger.Chiamate);
        Assert.InRange(_pinger.MassimoContemporanei, 2, 8);
    }

    [Fact]
    public async Task Timeout_e_tentativi_arrivano_dalle_impostazioni()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.0/30");
        await using (var db = _database.CreateContext())
        {
            await new SettingsService(db).SaveAsync(new ScanSettings { TimeoutMs = 500, Attempts = 3 }, Ct);
        }

        await ScansionaAsync();

        Assert.Equal((500, 3), _pinger.UltimiParametri);
    }

    // --- Stato corrente e campioni (spec storico-ip)

    [Fact]
    public async Task Stato_corrente_prima_risposta_risposta_successiva_e_nessuna_risposta()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.40/32");

        _pinger.Rispondono["10.100.2.40"] = 4;
        await ScansionaAsync(Ora(10, 9));
        var ip = await IpAsync("10.100.2.40");
        Assert.Equal(Ora(10, 9).UtcDateTime, ip.PrimoVisto);
        Assert.Equal(Ora(10, 9).UtcDateTime, ip.UltimoVisto);
        Assert.Equal(4, ip.UltimoRttMs);

        _pinger.Rispondono["10.100.2.40"] = 7;
        await ScansionaAsync(Ora(10, 15));
        ip = await IpAsync("10.100.2.40");
        Assert.Equal(Ora(10, 9).UtcDateTime, ip.PrimoVisto);
        Assert.Equal(Ora(10, 15).UtcDateTime, ip.UltimoVisto);
        Assert.Equal(7, ip.UltimoRttMs);

        _pinger.Rispondono.Clear();
        await ScansionaAsync(Ora(10, 16));
        ip = await IpAsync("10.100.2.40");
        Assert.Equal(Ora(10, 15).UtcDateTime, ip.UltimoVisto);
        Assert.Equal(7, ip.UltimoRttMs);
    }

    [Fact]
    public async Task Salva_un_campione_per_ip_con_esito_e_rtt()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.0/30");
        _pinger.Rispondono["10.100.2.1"] = 3;

        var ciclo = await ScansionaAsync();

        var campioni = await ConDbAsync(db => db.PingSamples.Where(p => p.ScanRunId == ciclo.Id).ToListAsync(Ct));
        Assert.Equal(2, campioni.Count);
        Assert.Single(campioni, c => c.Riuscito && c.RttMs == 3);
        Assert.Single(campioni, c => !c.Riuscito && c.RttMs is null);
    }

    // --- Rete collegata e MAC (spec gestione-reti, scansione)

    [Fact]
    public async Task Calcola_se_la_rete_e_collegata_al_server()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.0/24");
        await AggiungiReteAsync("Remota", "10.100.8.0/24");
        _interfacce.Indirizzi.Add("10.100.2.5");

        await ScansionaAsync();

        var reti = await ConDbAsync(db => db.Networks.ToDictionaryAsync(n => n.Nome, n => n.CollegataAlServer, Ct));
        Assert.True(reti["Uffici"]);
        Assert.False(reti["Remota"]);
    }

    [Fact]
    public async Task Mac_trovato_non_trovato_e_rete_instradata()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.0/24");
        await AggiungiReteAsync("Remota", "10.100.8.0/24");
        _interfacce.Indirizzi.Add("10.100.2.5");
        _pinger.Rispondono["10.100.2.20"] = 1;
        _pinger.Rispondono["10.100.8.10"] = 1;
        _arp.Voci["10.100.2.20"] = "00-11-22-33-44-55";
        _arp.Voci["10.100.2.21"] = "00-11-22-33-44-66"; // non risponde al ping: niente MAC
        _arp.Voci["10.100.8.10"] = "00-11-22-33-44-77"; // rete instradata: la voce sarebbe del router

        await ScansionaAsync(Ora(10, 9));

        var trovato = await IpAsync("10.100.2.20");
        Assert.Equal("00-11-22-33-44-55", trovato.Mac);
        Assert.Equal(Ora(10, 9).UtcDateTime, trovato.MacVistoIl);
        Assert.Null((await IpAsync("10.100.2.21")).Mac);
        Assert.Null((await IpAsync("10.100.8.10")).Mac);

        _arp.Voci.Remove("10.100.2.20");
        await ScansionaAsync(Ora(10, 10));

        var invariato = await IpAsync("10.100.2.20");
        Assert.Equal("00-11-22-33-44-55", invariato.Mac);
        Assert.Equal(Ora(10, 9).UtcDateTime, invariato.MacVistoIl);
    }

    // --- DNS inverso e storico dei nomi (spec scansione, storico-ip)

    [Fact]
    public async Task Cerca_il_nome_anche_per_gli_ip_che_non_rispondono()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.30/32");
        _dns.Nomi["10.100.2.30"] = DnsLookupResult.Found("stampante-02.sit.local");

        await ScansionaAsync();

        Assert.Equal("stampante-02.sit.local", (await IpAsync("10.100.2.30")).HostnameCorrente);
    }

    [Fact]
    public async Task Usa_il_server_dns_impostato()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.30/32");
        await using (var db = _database.CreateContext())
        {
            await new SettingsService(db).SaveAsync(new ScanSettings { DnsServer = "10.100.1.10" }, Ct);
        }

        await ScansionaAsync();

        Assert.Equal(["10.100.1.10"], _dns.ServerUsati);
    }

    [Fact]
    public async Task Storico_dei_nomi_primo_nome_invariato_cambiato_e_rimosso()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.30/32");
        var ip = "10.100.2.30";

        _dns.Nomi[ip] = DnsLookupResult.Found("pc-rossi.sit.local");
        await ScansionaAsync(Ora(10, 9));
        _dns.Nomi[ip] = DnsLookupResult.Found("pc-rossi.sit.local");
        await ScansionaAsync(Ora(10, 10));

        var storico = await ConDbAsync(db => db.HostnameHistory.ToListAsync(Ct));
        var primo = Assert.Single(storico);
        Assert.Equal(("pc-rossi.sit.local", Ora(10, 9).UtcDateTime, (DateTime?)null), (primo.Hostname, primo.VistoDal, primo.VistoFinoAl));

        _dns.Nomi[ip] = DnsLookupResult.Found("pc-bianchi.sit.local");
        await ScansionaAsync(Ora(10, 11));

        storico = await ConDbAsync(db => db.HostnameHistory.OrderBy(h => h.Id).ToListAsync(Ct));
        Assert.Equal(2, storico.Count);
        Assert.Equal(Ora(10, 11).UtcDateTime, storico[0].VistoFinoAl);
        Assert.Equal(("pc-bianchi.sit.local", Ora(10, 11).UtcDateTime, (DateTime?)null), (storico[1].Hostname, storico[1].VistoDal, storico[1].VistoFinoAl));
        Assert.Equal("pc-bianchi.sit.local", (await IpAsync(ip)).HostnameCorrente);

        _dns.Nomi[ip] = DnsLookupResult.NotFound;
        await ScansionaAsync(Ora(10, 12));

        Assert.Null((await IpAsync(ip)).HostnameCorrente);
        Assert.Equal(Ora(10, 12).UtcDateTime, (await ConDbAsync(db => db.HostnameHistory.OrderBy(h => h.Id).ToListAsync(Ct)))[1].VistoFinoAl);
    }

    [Fact]
    public async Task Un_errore_dns_lascia_invariati_nome_e_storico()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.30/32");
        _dns.Nomi["10.100.2.30"] = DnsLookupResult.Found("pc-rossi.sit.local");
        await ScansionaAsync(Ora(10, 9));

        _dns.Nomi["10.100.2.30"] = DnsLookupResult.Error;
        await ScansionaAsync(Ora(10, 10));

        Assert.Equal("pc-rossi.sit.local", (await IpAsync("10.100.2.30")).HostnameCorrente);
        Assert.Null(Assert.Single(await ConDbAsync(db => db.HostnameHistory.ToListAsync(Ct))).VistoFinoAl);
    }

    [Fact]
    public async Task Il_nome_si_confronta_senza_maiuscole()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.30/32");
        _dns.Nomi["10.100.2.30"] = DnsLookupResult.Found("pc-rossi.sit.local");
        await ScansionaAsync(Ora(10, 9));

        _dns.Nomi["10.100.2.30"] = DnsLookupResult.Found("PC-ROSSI.sit.local");
        await ScansionaAsync(Ora(10, 10));

        Assert.Single(await ConDbAsync(db => db.HostnameHistory.ToListAsync(Ct)));
    }

    // --- Presenza giornaliera (spec storico-ip)

    [Fact]
    public async Task Presenza_giornaliera_su_piu_cicli_dello_stesso_giorno()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.40/32");
        for (var ora = 0; ora < 24; ora++)
        {
            if (ora % 3 == 0)
            {
                _pinger.Rispondono["10.100.2.40"] = 1;
            }
            else
            {
                _pinger.Rispondono.Clear();
            }

            // Dalle 23 UTC del 9/12 alle 22 UTC del 10/12: nel fuso UTC+1 è tutto il 10/12, dalle 00 alle 23
            await ScansionaAsync(Ora(9, 23).AddHours(ora));
        }

        var presenza = await ConDbAsync(db => db.DailyPresence.SingleAsync(d => d.Data == new DateOnly(2026, 12, 10), Ct));
        Assert.Equal((24, 8), (presenza.Scansioni, presenza.Risposte));
    }

    [Fact]
    public async Task Un_ciclo_alle_23_59_ora_del_server_conta_in_quel_giorno()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.40/32");

        await ScansionaAsync(Ora(10, 22, 59)); // 23:59 del 10/12 in UTC+1

        Assert.Equal(new DateOnly(2026, 12, 10), (await ConDbAsync(db => db.DailyPresence.SingleAsync(Ct))).Data);
    }

    // --- Registro dei cicli (spec scansione)

    [Fact]
    public async Task Un_ciclo_completato_registra_esito_e_conteggi()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.0/30");
        _pinger.Rispondono["10.100.2.2"] = 1;

        var ciclo = await ScansionaAsync(Ora(10, 9));

        var salvato = await ConDbAsync(db => db.ScanRuns.SingleAsync(Ct));
        Assert.Equal(ciclo.Id, salvato.Id);
        Assert.Equal(ScanOutcome.Ok, salvato.Esito);
        Assert.Equal(Ora(10, 9).UtcDateTime, salvato.Inizio);
        Assert.NotNull(salvato.Fine);
        Assert.Equal((2, 1), (salvato.IpControllati, salvato.IpAttivi));
    }

    [Fact]
    public async Task Un_errore_durante_il_ciclo_lo_registra_con_esito_errore()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.0/30");
        _pinger.Errore = _ => new InvalidOperationException("guasto simulato");

        var ciclo = await ScansionaAsync();

        Assert.Equal(ScanOutcome.Errore, ciclo.Esito);
        var salvato = await ConDbAsync(db => db.ScanRuns.SingleAsync(Ct));
        Assert.Equal(ScanOutcome.Errore, salvato.Esito);
        Assert.NotNull(salvato.Fine);
    }

    // --- Conservazione (spec storico-ip)

    [Fact]
    public async Task Cancella_i_campioni_vecchi_e_conserva_riepiloghi_storico_e_cicli()
    {
        await AggiungiReteAsync("Uffici", "10.100.2.30/32");
        _pinger.Rispondono["10.100.2.30"] = 1;
        _dns.Nomi["10.100.2.30"] = DnsLookupResult.Found("pc-rossi.sit.local");
        var inizio = Ora(1, 9);

        await ScansionaAsync(inizio.AddDays(-200));
        await ScansionaAsync(inizio.AddDays(-181));
        await ScansionaAsync(inizio.AddDays(-179));
        await ScansionaAsync(inizio);

        Assert.Equal(2, await ConDbAsync(db => db.PingSamples.CountAsync(Ct)));
        Assert.Equal(4, await ConDbAsync(db => db.ScanRuns.CountAsync(Ct)));
        Assert.Equal(4, await ConDbAsync(db => db.DailyPresence.CountAsync(Ct)));
        Assert.Single(await ConDbAsync(db => db.HostnameHistory.ToListAsync(Ct)));
    }
}
