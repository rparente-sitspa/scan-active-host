using System.Net;
using System.Net.NetworkInformation;

namespace IpMonitor.Core.Probing;

/// <summary>
/// Ping ICMP con <see cref="Ping"/>: su Windows usa IcmpSendEcho2 e non richiede privilegi di amministratore.
/// </summary>
public sealed class IcmpPinger : IPinger
{
    private static readonly byte[] s_payload = new byte[32];

    public Task<PingResult> PingAsync(IPAddress address, int timeoutMs, int attempts, CancellationToken cancellationToken) =>
        WithRetriesAsync(() => PingOnceAsync(address, timeoutMs, cancellationToken), attempts);

    /// <summary>Ripete il ping fino a <paramref name="attempts"/> volte e si ferma alla prima risposta.</summary>
    internal static async Task<PingResult> WithRetriesAsync(Func<Task<PingResult>> pingOnce, int attempts)
    {
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            var result = await pingOnce().ConfigureAwait(false);
            if (result.Success)
            {
                return result;
            }
        }

        return PingResult.Failed;
    }

    /// <summary>
    /// Solo l'echo reply conta: una risposta "destinazione non raggiungibile" inviata da un router
    /// non dice nulla sull'host.
    /// </summary>
    internal static bool IsSuccess(IPStatus status) => status == IPStatus.Success;

    private static async Task<PingResult> PingOnceAsync(IPAddress address, int timeoutMs, CancellationToken cancellationToken)
    {
        using var ping = new Ping();
        try
        {
            var reply = await ping.SendPingAsync(address, TimeSpan.FromMilliseconds(timeoutMs), s_payload, options: null, cancellationToken)
                .ConfigureAwait(false);
            return IsSuccess(reply.Status) ? new PingResult(true, reply.RoundtripTime) : PingResult.Failed;
        }
        catch (PingException)
        {
            return PingResult.Failed;
        }
    }
}
