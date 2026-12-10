using IpMonitor.Core.Probing;

namespace IpMonitor.Core.Tests.Probing;

public class LocalInterfacesTests
{
    [Fact]
    public void Restituisce_gli_indirizzi_ipv4_della_macchina()
    {
        Assert.NotEmpty(new LocalInterfaces().GetIpv4Addresses());
    }
}
