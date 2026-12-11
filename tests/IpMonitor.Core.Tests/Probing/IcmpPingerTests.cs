using System.Net;
using IpMonitor.Core.Probing;

namespace IpMonitor.Core.Tests.Probing;

public class IcmpPingerTests
{
    [Fact]
    public async Task Il_loopback_risponde()
    {
        var risultato = await new IcmpPinger().PingAsync(IPAddress.Loopback, timeoutMs: 1000, attempts: 1, TestContext.Current.CancellationToken);

        Assert.True(risultato.Success);
        Assert.NotNull(risultato.RttMs);
    }

    [Fact]
    public async Task Un_indirizzo_di_documentazione_non_risponde()
    {
        // 192.0.2.0/24 (TEST-NET-1) è riservato alla documentazione: nessuno risponde
        var risultato = await new IcmpPinger().PingAsync(IPAddress.Parse("192.0.2.1"), timeoutMs: 200, attempts: 2, TestContext.Current.CancellationToken);

        Assert.False(risultato.Success);
        Assert.Null(risultato.RttMs);
    }

    [Fact]
    public async Task Risposta_al_primo_tentativo_senza_secondo()
    {
        var chiamate = 0;

        var risultato = await IcmpPinger.WithRetriesAsync(
            () => { chiamate++; return Task.FromResult(new PingResult(true, 3)); }, attempts: 2);

        Assert.Equal(new PingResult(true, 3), risultato);
        Assert.Equal(1, chiamate);
    }

    [Fact]
    public async Task Risposta_al_secondo_tentativo()
    {
        var esiti = new Queue<PingResult>([PingResult.Failed, new PingResult(true, 5)]);

        var risultato = await IcmpPinger.WithRetriesAsync(() => Task.FromResult(esiti.Dequeue()), attempts: 2);

        Assert.True(risultato.Success);
        Assert.Empty(esiti);
    }

    [Fact]
    public async Task Nessuna_risposta_dopo_tutti_i_tentativi()
    {
        var chiamate = 0;

        var risultato = await IcmpPinger.WithRetriesAsync(
            () => { chiamate++; return Task.FromResult(PingResult.Failed); }, attempts: 3);

        Assert.False(risultato.Success);
        Assert.Equal(3, chiamate);
    }

    [Theory]
    [InlineData(System.Net.NetworkInformation.IPStatus.Success, true)]
    [InlineData(System.Net.NetworkInformation.IPStatus.TimedOut, false)]
    [InlineData(System.Net.NetworkInformation.IPStatus.DestinationHostUnreachable, false)]
    [InlineData(System.Net.NetworkInformation.IPStatus.DestinationNetworkUnreachable, false)]
    [InlineData(System.Net.NetworkInformation.IPStatus.TtlExpired, false)]
    public void Conta_solo_l_echo_reply(System.Net.NetworkInformation.IPStatus stato, bool riuscito)
    {
        Assert.Equal(riuscito, IcmpPinger.IsSuccess(stato));
    }
}
