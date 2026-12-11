using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using DnsClient;
using DnsClient.Protocol;

namespace IpMonitor.Core.Probing;

/// <summary>
/// Ricerca PTR con DnsClient: permette di scegliere il server DNS e distingue
/// "nessun record" da "errore", come richiede lo storico dei nomi.
/// </summary>
public sealed class DnsClientReverseResolver(TimeSpan timeout) : IReverseDnsResolver
{
    private readonly ConcurrentDictionary<string, LookupClient> _clients = new();

    public DnsClientReverseResolver()
        : this(TimeSpan.FromSeconds(2))
    {
    }

    public async Task<DnsLookupResult> ReverseLookupAsync(IPAddress address, string? dnsServer, CancellationToken cancellationToken)
    {
        var client = _clients.GetOrAdd(dnsServer ?? string.Empty, CreateClient);
        try
        {
            var response = await client.QueryReverseAsync(address, cancellationToken).ConfigureAwait(false);
            return Classify(
                response.HasError,
                response.Header.ResponseCode,
                response.Answers.PtrRecords().Select(r => r.PtrDomainName.Value));
        }
        catch (DnsResponseException)
        {
            return DnsLookupResult.Error;
        }
        catch (SocketException)
        {
            return DnsLookupResult.Error;
        }
    }

    internal static DnsLookupResult Classify(bool hasError, DnsHeaderResponseCode code, IEnumerable<string> ptrNames)
    {
        if (hasError)
        {
            return code == DnsHeaderResponseCode.NotExistentDomain ? DnsLookupResult.NotFound : DnsLookupResult.Error;
        }

        var name = ptrNames.FirstOrDefault();
        return name is null ? DnsLookupResult.NotFound : DnsLookupResult.Found(Normalize(name));
    }

    /// <summary>Minuscolo e senza il punto finale, così "PC-ROSSI.sit.local." e "pc-rossi.sit.local" coincidono.</summary>
    internal static string Normalize(string name) => name.Trim().TrimEnd('.').ToLowerInvariant();

    private LookupClient CreateClient(string server)
    {
        var options = server.Length == 0
            ? new LookupClientOptions()
            : new LookupClientOptions(IPAddress.Parse(server));
        options.Timeout = timeout;
        options.Retries = 1;
        options.UseCache = false;
        options.ThrowDnsErrors = false;
        return new LookupClient(options);
    }
}
