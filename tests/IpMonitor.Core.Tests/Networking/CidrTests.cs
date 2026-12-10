using IpMonitor.Core.Networking;

namespace IpMonitor.Core.Tests.Networking;

public class CidrTests
{
    [Theory]
    [InlineData("10.100.2.0/24", "10.100.2.0/24")]
    [InlineData("10.100.2.77/24", "10.100.2.0/24")]
    [InlineData(" 192.168.1.130/25 ", "192.168.1.128/25")]
    [InlineData("10.1.2.3", "10.1.2.3/32")]
    [InlineData("0.0.0.0/0", "0.0.0.0/0")]
    public void Normalizza_all_indirizzo_di_rete(string testo, string atteso)
    {
        Assert.Equal(atteso, Cidr.Parse(testo).ToString());
    }

    [Theory]
    [InlineData("10.100.300.0/24")]
    [InlineData("10.100.2.0/33")]
    [InlineData("10.100.2.0/-1")]
    [InlineData("10.100.2/24")]
    [InlineData("10.100.2.0.1/24")]
    [InlineData("10.100.2.x/24")]
    [InlineData("10.100.2.0/")]
    [InlineData("fe80::/64")]
    [InlineData("")]
    [InlineData("   ")]
    public void Rifiuta_cidr_non_validi(string testo)
    {
        Assert.False(Cidr.TryParse(testo, out _));
        var errore = Assert.Throws<FormatException>(() => Cidr.Parse(testo));
        Assert.Contains("CIDR non valido", errore.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Una_24_ha_254_host_esclusi_rete_e_broadcast()
    {
        var host = Cidr.Parse("10.100.2.0/24").Hosts().Select(Ipv4.Format).ToList();

        Assert.Equal(254, host.Count);
        Assert.Equal("10.100.2.1", host[0]);
        Assert.Equal("10.100.2.254", host[^1]);
    }

    [Theory]
    [InlineData("10.0.0.0/30", new[] { "10.0.0.1", "10.0.0.2" })]
    [InlineData("10.0.0.0/31", new[] { "10.0.0.0", "10.0.0.1" })]
    [InlineData("10.0.0.7/32", new[] { "10.0.0.7" })]
    public void Reti_piccole(string testo, string[] attesi)
    {
        Assert.Equal(attesi, Cidr.Parse(testo).Hosts().Select(Ipv4.Format));
    }

    [Theory]
    [InlineData("10.100.2.0/24", 254)]
    [InlineData("10.0.0.0/20", 4094)]
    [InlineData("10.0.0.0/31", 2)]
    [InlineData("10.0.0.0/32", 1)]
    public void Conta_gli_host(string testo, long attesi)
    {
        Assert.Equal(attesi, Cidr.Parse(testo).HostCount);
    }

    [Theory]
    [InlineData("10.100.2.0/24", "10.100.2.5", true)]
    [InlineData("10.100.2.0/24", "10.100.3.5", false)]
    [InlineData("0.0.0.0/0", "8.8.8.8", true)]
    public void Contiene_un_indirizzo(string rete, string ip, bool atteso)
    {
        Assert.Equal(atteso, Cidr.Parse(rete).Contains(Ipv4.Parse(ip)));
    }

    [Theory]
    [InlineData("10.100.0.0/22", "10.100.2.0/24", true)]
    [InlineData("10.100.2.0/24", "10.100.0.0/22", true)]
    [InlineData("10.100.2.0/24", "10.100.2.0/24", true)]
    [InlineData("10.100.2.0/24", "10.100.3.0/24", false)]
    [InlineData("10.100.2.0/25", "10.100.2.128/25", false)]
    public void Riconosce_le_sovrapposizioni(string a, string b, bool atteso)
    {
        Assert.Equal(atteso, Cidr.Parse(a).Overlaps(Cidr.Parse(b)));
    }

    [Fact]
    public void Converte_indirizzi_in_numeri_e_ritorno()
    {
        Assert.Equal(0x0A640205u, Ipv4.Parse("10.100.2.5"));
        Assert.Equal("255.255.255.255", Ipv4.Format(uint.MaxValue));
    }
}
