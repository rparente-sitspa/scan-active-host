using System.Net;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Probing;

namespace IpMonitor.Core.Tests.Scanning;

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

    public async Task<PingResult> PingAsync(IPAddress address, int timeoutMs, int attempts, CancellationToken cancellationToken)
    {
        var corrente = Interlocked.Increment(ref _inCorso);
        InterlockedMax(ref _massimo, corrente);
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

    public Task<DnsLookupResult> ReverseLookupAsync(IPAddress address, string? dnsServer, CancellationToken cancellationToken)
    {
        lock (ServerUsati)
        {
            ServerUsati.Add(dnsServer);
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
