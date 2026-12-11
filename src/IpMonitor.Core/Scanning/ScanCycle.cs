using System.Collections.Concurrent;
using System.Net;
using IpMonitor.Core.Data;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Probing;
using IpMonitor.Core.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IpMonitor.Core.Scanning;

/// <summary>
/// Un ciclo di scansione completo (spec scansione e storico-ip): ping, ARP, DNS inverso,
/// aggiornamento di stato corrente, campioni, presenza giornaliera e storico dei nomi.
/// Il ciclo legge soltanto: non modifica nulla su rete, DNS o DHCP.
/// </summary>
public sealed partial class ScanCycle(
    IpMonitorDbContext db,
    IPinger pinger,
    IReverseDnsResolver dns,
    IArpTable arp,
    ILocalInterfaces localInterfaces,
    TimeProvider time,
    TimeZoneInfo serverTimeZone,
    ILogger<ScanCycle> logger)
{
    /// <summary>Limite alle query DNS contemporanee, per non sovraccaricare il server DNS.</summary>
    private const int MaxDnsParallelism = 16;

    private sealed record Target(IpAddress Ip, bool Connected, int NetworkId);

    private sealed record Observation(PingResult Ping, DnsLookupResult Dns);

    /// <summary>Un ciclo su tutte le reti attive.</summary>
    public Task<ScanRun> RunAsync(CancellationToken cancellationToken) => RunAsync(null, cancellationToken);

    /// <summary>Un ciclo sulle reti indicate che sono ancora attive; con null, su tutte le reti attive.</summary>
    public async Task<ScanRun> RunAsync(IReadOnlyCollection<int>? networkIds, CancellationToken cancellationToken)
    {
        var run = new ScanRun { Inizio = time.GetUtcNow().UtcDateTime };
        db.ScanRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        LogCycleStarted(run.Id);

        try
        {
            var targets = await PrepareTargetsAsync(run, networkIds, cancellationToken).ConfigureAwait(false);

            // Dopo le reti: così comprende anche una rete aggiunta un attimo prima dell'avvio.
            var settings = await new SettingsService(db).LoadForNetworksAsync(cancellationToken).ConfigureAwait(false);
            var observations = await ObserveAsync(targets, settings, cancellationToken).ConfigureAwait(false);
            var arpTable = targets.Any(t => t.Connected) ? arp.Read() : new Dictionary<uint, string>();

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await RecordAsync(run, targets, observations, arpTable, cancellationToken).ConfigureAwait(false);

            run.Fine = time.GetUtcNow().UtcDateTime;
            run.Esito = ScanOutcome.Ok;
            run.IpControllati = targets.Count;
            run.IpAttivi = observations.Values.Count(o => o.Ping.Success);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            LogCycleCompleted(run.Id, run.IpControllati, run.IpAttivi);

            await DeleteOldSamplesAsync(settings, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Un arresto del servizio (cancellazione) lascia il ciclo aperto: al riavvio diventa "interrotto".
            LogCycleFailed(ex, run.Id);
            await MarkFailedAsync(run.Id, cancellationToken).ConfigureAwait(false);
            run.Esito = ScanOutcome.Errore;
        }

        return run;
    }

    /// <summary>
    /// Reti attive (tra quelle scelte, se indicate), rete collegata al server e un record per ogni host.
    /// Un indirizzo ha una sola riga: se era di un'altra rete passa a quella che ora lo scansiona, con tutto il suo storico.
    /// Le reti scansionate restano registrate con il ciclo.
    /// </summary>
    private async Task<List<Target>> PrepareTargetsAsync(ScanRun run, IReadOnlyCollection<int>? networkIds, CancellationToken cancellationToken)
    {
        var local = localInterfaces.GetIpv4Addresses();
        var query = db.Networks.Where(n => n.Attiva);
        if (networkIds is not null)
        {
            var chosen = networkIds.ToList();
            query = query.Where(n => chosen.Contains(n.Id));
        }

        var networks = await query.OrderBy(n => n.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        var existing = await db.IpAddresses.ToDictionaryAsync(i => (uint)i.IndirizzoNum, cancellationToken).ConfigureAwait(false);

        var targets = new List<Target>();
        foreach (var network in networks)
        {
            db.ScanRunNetworks.Add(new ScanRunNetwork { ScanRunId = run.Id, NetworkId = network.Id });
            var cidr = Cidr.Parse(network.Cidr);
            network.CollegataAlServer = local.Any(cidr.Contains);

            foreach (var address in cidr.Hosts())
            {
                if (!existing.TryGetValue(address, out var ip))
                {
                    ip = new IpAddress { NetworkId = network.Id, Indirizzo = Ipv4.Format(address), IndirizzoNum = address };
                    db.IpAddresses.Add(ip);
                }

                ip.NetworkId = network.Id;
                targets.Add(new Target(ip, network.CollegataAlServer, network.Id));
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        LogTargets(targets.Count, networks.Count, run.Inizio);
        return targets;
    }

    /// <summary>
    /// Una rete alla volta, in ordine di id: ping e DNS inverso in parallelo, con i ping contemporanei, il timeout,
    /// i tentativi e il server DNS della rete (design D21).
    /// </summary>
    private async Task<Dictionary<int, Observation>> ObserveAsync(
        List<Target> targets, Dictionary<int, ScanSettings> settings, CancellationToken cancellationToken)
    {
        var observations = new Dictionary<int, Observation>();
        foreach (var network in targets.GroupBy(t => t.NetworkId))
        {
            var networkSettings = settings[network.Key];
            foreach (var (id, observation) in await ObserveNetworkAsync([.. network], networkSettings, cancellationToken).ConfigureAwait(false))
            {
                observations[id] = observation;
            }
        }

        return observations;
    }

    private async Task<Dictionary<int, Observation>> ObserveNetworkAsync(List<Target> targets, ScanSettings settings, CancellationToken cancellationToken)
    {
        var pings = new ConcurrentDictionary<int, PingResult>();
        await Parallel.ForEachAsync(
            targets,
            new ParallelOptions { MaxDegreeOfParallelism = settings.Parallelism, CancellationToken = cancellationToken },
            async (target, ct) => pings[target.Ip.Id] = await pinger
                .PingAsync(IPAddress.Parse(target.Ip.Indirizzo), settings.TimeoutMs, settings.Attempts, ct).ConfigureAwait(false))
            .ConfigureAwait(false);

        var names = new ConcurrentDictionary<int, DnsLookupResult>();
        await Parallel.ForEachAsync(
            targets,
            new ParallelOptions { MaxDegreeOfParallelism = Math.Min(settings.Parallelism, MaxDnsParallelism), CancellationToken = cancellationToken },
            async (target, ct) => names[target.Ip.Id] = await dns
                .ReverseLookupAsync(IPAddress.Parse(target.Ip.Indirizzo), settings.DnsServer, ct).ConfigureAwait(false))
            .ConfigureAwait(false);

        return targets.ToDictionary(t => t.Ip.Id, t => new Observation(pings[t.Ip.Id], names[t.Ip.Id]));
    }

    private async Task RecordAsync(
        ScanRun run,
        List<Target> targets,
        Dictionary<int, Observation> observations,
        IReadOnlyDictionary<uint, string> arpTable,
        CancellationToken cancellationToken)
    {
        var now = run.Inizio;
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, serverTimeZone));
        var ids = targets.ConvertAll(t => t.Ip.Id);

        var presence = await db.DailyPresence.Where(d => d.Data == day && ids.Contains(d.IpId))
            .ToDictionaryAsync(d => d.IpId, cancellationToken).ConfigureAwait(false);
        var openNames = await db.HostnameHistory.Where(h => h.VistoFinoAl == null && ids.Contains(h.IpId))
            .ToDictionaryAsync(h => h.IpId, cancellationToken).ConfigureAwait(false);

        foreach (var (ip, connected, _) in targets)
        {
            var (ping, name) = observations[ip.Id];

            db.PingSamples.Add(new PingSample { ScanRunId = run.Id, IpId = ip.Id, Riuscito = ping.Success, RttMs = ping.RttMs });

            if (ping.Success)
            {
                ip.PrimoVisto ??= now;
                ip.UltimoVisto = now;
                ip.UltimoRttMs = ping.RttMs;

                // Il MAC si legge solo per le reti collegate: su quelle instradate la voce ARP sarebbe del router.
                if (connected && arpTable.TryGetValue((uint)ip.IndirizzoNum, out var mac))
                {
                    ip.Mac = mac;
                    ip.MacVistoIl = now;
                }
            }

            if (!presence.TryGetValue(ip.Id, out var today))
            {
                today = new DailyPresence { IpId = ip.Id, Data = day };
                db.DailyPresence.Add(today);
            }

            today.Scansioni++;
            today.Risposte += ping.Success ? 1 : 0;

            UpdateHostname(ip, name, openNames.GetValueOrDefault(ip.Id), now);
        }
    }

    private void UpdateHostname(IpAddress ip, DnsLookupResult result, HostnameHistory? open, DateTime now)
    {
        switch (result.Status)
        {
            case DnsLookupStatus.Found when string.Equals(open?.Hostname, result.Hostname, StringComparison.OrdinalIgnoreCase):
                ip.HostnameCorrente = open!.Hostname;
                break;

            case DnsLookupStatus.Found:
                open?.VistoFinoAl = now;
                db.HostnameHistory.Add(new HostnameHistory { IpId = ip.Id, Hostname = result.Hostname!, VistoDal = now });
                ip.HostnameCorrente = result.Hostname;
                break;

            case DnsLookupStatus.NotFound:
                open?.VistoFinoAl = now;
                ip.HostnameCorrente = null;
                break;

            case DnsLookupStatus.Error:
                // Il DNS non ha risposto: non si sa se il nome esiste, quindi non si cambia nulla.
                break;
        }
    }

    /// <summary>
    /// Cancella i campioni più vecchi della conservazione della rete del loro IP, per ogni rete, anche disattivata
    /// (spec storico-ip, design D21). Le reti con la stessa conservazione si puliscono insieme.
    /// </summary>
    private async Task DeleteOldSamplesAsync(Dictionary<int, ScanSettings> settings, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var deleted = 0;
        foreach (var group in settings.GroupBy(s => s.Value.RetentionDays))
        {
            var cutoff = now.AddDays(-group.Key);
            var networks = group.Select(s => s.Key).ToList();
            deleted += await db.PingSamples
                .Where(p => db.ScanRuns.Any(r => r.Id == p.ScanRunId && r.Inizio < cutoff)
                    && db.IpAddresses.Any(i => i.Id == p.IpId && networks.Contains(i.NetworkId)))
                .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        }

        if (deleted > 0)
        {
            LogSamplesDeleted(deleted);
        }
    }

    private async Task MarkFailedAsync(int runId, CancellationToken cancellationToken)
    {
        try
        {
            db.ChangeTracker.Clear();
            var now = time.GetUtcNow().UtcDateTime;
            await db.ScanRuns.Where(r => r.Id == runId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Esito, ScanOutcome.Errore).SetProperty(r => r.Fine, now), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Se il database non è scrivibile non si può registrare l'errore: resta il log.
            LogCannotRecordFailure(ex, runId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Ciclo {RunId} avviato")]
    private partial void LogCycleStarted(int runId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "{Targets} indirizzi da scansionare in {Networks} reti attive ({Now:u})")]
    private partial void LogTargets(int targets, int networks, DateTime now);

    [LoggerMessage(Level = LogLevel.Information, Message = "Ciclo {RunId} completato: {Checked} IP controllati, {Active} attivi")]
    private partial void LogCycleCompleted(int runId, int @checked, int active);

    [LoggerMessage(Level = LogLevel.Error, Message = "Ciclo {RunId} terminato con un errore")]
    private partial void LogCycleFailed(Exception exception, int runId);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Impossibile registrare l'errore del ciclo {RunId} nel database")]
    private partial void LogCannotRecordFailure(Exception exception, int runId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Cancellati {Samples} campioni più vecchi della conservazione della loro rete")]
    private partial void LogSamplesDeleted(int samples);
}
