using DnsClient;
using IpMonitor.Core.Probing;

namespace IpMonitor.Core.Tests.Probing;

public class DnsClientReverseResolverTests
{
    [Theory]
    [InlineData("pc-rossi.sit.local.", "pc-rossi.sit.local")]
    [InlineData("PC-ROSSI.Sit.Local", "pc-rossi.sit.local")]
    [InlineData("  stampante-02.sit.local.  ", "stampante-02.sit.local")]
    public void Normalizza_i_nomi(string grezzo, string atteso)
    {
        Assert.Equal(atteso, DnsClientReverseResolver.Normalize(grezzo));
    }

    [Fact]
    public void Un_record_ptr_e_un_nome_trovato()
    {
        var esito = DnsClientReverseResolver.Classify(hasError: false, DnsHeaderResponseCode.NoError, ["pc-rossi.sit.local."]);

        Assert.Equal(DnsLookupResult.Found("pc-rossi.sit.local"), esito);
    }

    [Fact]
    public void Nxdomain_significa_nessun_record()
    {
        var esito = DnsClientReverseResolver.Classify(hasError: true, DnsHeaderResponseCode.NotExistentDomain, []);

        Assert.Equal(DnsLookupResult.NotFound, esito);
    }

    [Fact]
    public void Una_risposta_vuota_significa_nessun_record()
    {
        var esito = DnsClientReverseResolver.Classify(hasError: false, DnsHeaderResponseCode.NoError, []);

        Assert.Equal(DnsLookupResult.NotFound, esito);
    }

    [Theory]
    [InlineData(DnsHeaderResponseCode.ServerFailure)]
    [InlineData(DnsHeaderResponseCode.Refused)]
    public void Gli_errori_del_server_sono_errori(DnsHeaderResponseCode codice)
    {
        var esito = DnsClientReverseResolver.Classify(hasError: true, codice, []);

        Assert.Equal(DnsLookupStatus.Error, esito.Status);
    }

    [Fact]
    public async Task Un_server_dns_irraggiungibile_e_un_errore()
    {
        // Nessun server DNS risponde su 192.0.2.53 (TEST-NET-1)
        var resolver = new DnsClientReverseResolver(TimeSpan.FromMilliseconds(300));

        var esito = await resolver.ReverseLookupAsync(System.Net.IPAddress.Parse("10.0.0.1"), "192.0.2.53", TestContext.Current.CancellationToken);

        Assert.Equal(DnsLookupStatus.Error, esito.Status);
    }
}
