using System.Net;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Probing;
using IpMonitor.Core.Scanning;

namespace IpMonitor.Core.Tests.Scanning;

public sealed record PingCall(string Indirizzo, int Timeout, int Tentativi, int Contemporanei, int Inizio, int Fine);

/// <summary>Risponde solo agli indirizzi configurati e misura quanti ping sono in corso insieme.</summary>
public sealed class FakePinger : IPinger
{
    private int _inCorso;
    private int _massimo;

    public Dictionary<string, double> Rispondono { get; } = [];

    public Func<string, Exception?> Errore { get; set; } = _ => null;

    public int MassimoContemporanei => _massimo;

    public int Chiamate { get; private set; }

    public (int Timeout, int Tentativi) UltimiParametri { get; private set; }

    /// <summary>Ogni ping: indirizzo, parametri, ping in corso alla partenza e ordine di inizio e di fine.</summary>
    public List<PingCall> Ping { get; } = [];

    private int _sequenza;

    public async Task<PingResult> PingAsync(IPAddress address, int timeoutMs, int attempts, CancellationToken cancellationToken)
    {
        var corrente = Interlocked.Increment(ref _inCorso);
        InterlockedMax(ref _massimo, corrente);
        var inizio = Interlocked.Increment(ref _sequenza);
        try
        {
            await Task.Delay(1, cancellationToken);
            lock (this)
            {
                Chiamate++;
                UltimiParametri = (timeoutMs, attempts);
            }

            if (Errore(address.ToString()) is { } errore)
            {
                throw errore;
            }

            return Rispondono.TryGetValue(address.ToString(), out var rtt) ? new PingResult(true, rtt) : PingResult.Failed;
        }
        finally
        {
            Interlocked.Decrement(ref _inCorso);
            var fine = Interlocked.Increment(ref _sequenza);
            lock (Ping)
            {
                Ping.Add(new PingCall(address.ToString(), timeoutMs, attempts, corrente, inizio, fine));
            }
        }
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int attuale;
        while (value > (attuale = Volatile.Read(ref target)) && Interlocked.CompareExchange(ref target, value, attuale) != attuale)
        {
        }
    }
}

public sealed class FakeDns : IReverseDnsResolver
{
    public Dictionary<string, DnsLookupResult> Nomi { get; } = [];

    public List<string?> ServerUsati { get; } = [];

    /// <summary>Il server DNS usato per ogni indirizzo.</summary>
    public Dictionary<string, string?> ServerPerIndirizzo { get; } = [];

    public Task<DnsLookupResult> ReverseLookupAsync(IPAddress address, string? dnsServer, CancellationToken cancellationToken)
    {
        lock (ServerUsati)
        {
            ServerUsati.Add(dnsServer);
            ServerPerIndirizzo[address.ToString()] = dnsServer;
        }

        return Task.FromResult(Nomi.GetValueOrDefault(address.ToString(), DnsLookupResult.NotFound));
    }
}

public sealed class FakeArp : IArpTable
{
    public Dictionary<string, string> Voci { get; } = [];

    public IReadOnlyDictionary<uint, string> Read() => Voci.ToDictionary(v => Ipv4.Parse(v.Key), v => v.Value);
}

public sealed class FakeInterfaces : ILocalInterfaces
{
    public List<string> Indirizzi { get; } = [];

    public IReadOnlyList<uint> GetIpv4Addresses() => Indirizzi.ConvertAll(Ipv4.Parse);
}

/// <summary>Scheduler finto: dice se un ciclo è in corso ed esegue le operazioni esclusive solo quando non lo è.</summary>
public sealed class FakeScanControl : IScanControl
{
    public bool IsRunning { get; set; }

    public ScanRequestResult RequestImmediateScan(IReadOnlyCollection<int>? networkIds) =>
        IsRunning ? ScanRequestResult.AlreadyRunning : ScanRequestResult.Accepted;

    public async Task<bool> TryRunExclusiveAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (IsRunning)
        {
            return false;
        }

        await action(cancellationToken);
        return true;
    }
}
