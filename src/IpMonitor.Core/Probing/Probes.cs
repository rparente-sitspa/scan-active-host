using System.Net;

namespace IpMonitor.Core.Probing;

/// <summary>Esito del ping di un indirizzo, dopo tutti i tentativi.</summary>
public sealed record PingResult(bool Success, double? RttMs)
{
    public static readonly PingResult Failed = new(false, null);
}

public enum DnsLookupStatus
{
    /// <summary>Il DNS ha restituito un nome.</summary>
    Found,

    /// <summary>Il DNS ha risposto che il record PTR non esiste.</summary>
    NotFound,

    /// <summary>Errore o timeout: non si sa se il nome esiste.</summary>
    Error,
}

public sealed record DnsLookupResult(DnsLookupStatus Status, string? Hostname)
{
    public static readonly DnsLookupResult NotFound = new(DnsLookupStatus.NotFound, null);

    public static readonly DnsLookupResult Error = new(DnsLookupStatus.Error, null);

    public static DnsLookupResult Found(string hostname) => new(DnsLookupStatus.Found, hostname);
}

/// <summary>Ping ICMP con tentativi ripetuti.</summary>
public interface IPinger
{
    Task<PingResult> PingAsync(IPAddress address, int timeoutMs, int attempts, CancellationToken cancellationToken);
}

/// <summary>Ricerca DNS inversa (PTR). <c>dnsServer</c> null usa i server di sistema.</summary>
public interface IReverseDnsResolver
{
    Task<DnsLookupResult> ReverseLookupAsync(IPAddress address, string? dnsServer, CancellationToken cancellationToken);
}

/// <summary>Cache ARP del server: indirizzo IPv4 (come numero) e MAC nel formato 00-11-22-33-44-55.</summary>
public interface IArpTable
{
    IReadOnlyDictionary<uint, string> Read();
}

/// <summary>Indirizzi IPv4 delle interfacce di rete attive del server.</summary>
public interface ILocalInterfaces
{
    IReadOnlyList<uint> GetIpv4Addresses();
}
