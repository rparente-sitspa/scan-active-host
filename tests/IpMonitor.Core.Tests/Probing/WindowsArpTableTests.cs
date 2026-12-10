using System.Buffers.Binary;
using System.Text.RegularExpressions;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Probing;

namespace IpMonitor.Core.Tests.Probing;

public partial class WindowsArpTableTests
{
    private static byte[] Riga(string ip, byte[] mac, int stato)
    {
        var riga = new byte[WindowsArpTable.RowSize];
        BinaryPrimitives.WriteUInt16LittleEndian(riga, 2); // AF_INET
        BinaryPrimitives.WriteUInt32BigEndian(riga.AsSpan(4), Ipv4.Parse(ip));
        mac.CopyTo(riga, 40);
        BinaryPrimitives.WriteUInt32LittleEndian(riga.AsSpan(72), (uint)mac.Length);
        BinaryPrimitives.WriteInt32LittleEndian(riga.AsSpan(76), stato);
        return riga;
    }

    [Fact]
    public void Legge_indirizzo_e_mac_di_una_riga_raggiungibile()
    {
        var voce = WindowsArpTable.ParseRow(Riga("10.100.2.20", [0x00, 0x11, 0x22, 0x33, 0x44, 0x55], stato: 5));

        Assert.Equal((Ipv4.Parse("10.100.2.20"), "00-11-22-33-44-55"), voce);
    }

    [Theory]
    [InlineData(0)] // Unreachable
    [InlineData(1)] // Incomplete
    public void Scarta_le_voci_non_valide(int stato)
    {
        Assert.Null(WindowsArpTable.ParseRow(Riga("10.100.2.20", [0x00, 0x11, 0x22, 0x33, 0x44, 0x55], stato)));
    }

    [Fact]
    public void Scarta_mac_tutto_zeri_e_broadcast()
    {
        Assert.Null(WindowsArpTable.ParseRow(Riga("10.100.2.20", [0, 0, 0, 0, 0, 0], stato: 4)));
        Assert.Null(WindowsArpTable.ParseRow(Riga("10.100.2.255", [0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF], stato: 6)));
    }

    [Fact]
    public void Scarta_le_righe_ipv6()
    {
        var riga = Riga("10.100.2.20", [0x00, 0x11, 0x22, 0x33, 0x44, 0x55], stato: 5);
        BinaryPrimitives.WriteUInt16LittleEndian(riga, 23); // AF_INET6

        Assert.Null(WindowsArpTable.ParseRow(riga));
    }

    [Fact]
    public void Su_windows_legge_la_tabella_del_sistema()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "La cache ARP si legge solo su Windows");

        var tabella = new WindowsArpTable().Read();

        Assert.All(tabella.Values, mac => Assert.Matches(MacFormat(), mac));
    }

    [GeneratedRegex("^[0-9A-F]{2}(-[0-9A-F]{2}){5}$")]
    private static partial Regex MacFormat();
}
