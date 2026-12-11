using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace IpMonitor.Core.Probing;

/// <summary>
/// Legge la tabella dei vicini IPv4 del sistema con GetIpNetTable2 (iphlpapi.dll),
/// senza avviare processi né interpretare output che dipendono dalla lingua.
/// </summary>
public sealed partial class WindowsArpTable : IArpTable
{
    // Layout di MIB_IPNET_ROW2 (netioapi.h), 88 byte per riga.
    internal const int RowSize = 88;
    private const int TableHeaderSize = 8; // NumEntries (ULONG) allineato a 8
    private const ushort AfInet = 2;
    private const int AddressOffset = 4; // SOCKADDR_IN.sin_addr
    private const int MacOffset = 40;
    private const int MacLengthOffset = 72;
    private const int StateOffset = 76;
    private const int NlNeighborStateProbe = 2; // Probe, Delay, Stale, Reachable, Permanent sono validi

    public IReadOnlyDictionary<uint, string> Read() =>
        OperatingSystem.IsWindows() ? ReadWindows() : new Dictionary<uint, string>();

    [SupportedOSPlatform("windows")]
    private static Dictionary<uint, string> ReadWindows()
    {
        var entries = new Dictionary<uint, string>();
        var status = GetIpNetTable2(AfInet, out var table);
        if (status != 0)
        {
            return entries;
        }

        try
        {
            var count = Marshal.ReadInt32(table);
            var row = new byte[RowSize];
            for (var i = 0; i < count; i++)
            {
                Marshal.Copy(table + TableHeaderSize + (i * RowSize), row, 0, RowSize);
                if (ParseRow(row) is var (address, mac))
                {
                    entries[address] = mac;
                }
            }
        }
        finally
        {
            FreeMibTable(table);
        }

        return entries;
    }

    /// <summary>Indirizzo e MAC di una riga valida; null per righe IPv6, incomplete, irraggiungibili o con MAC nullo/broadcast.</summary>
    internal static (uint Address, string Mac)? ParseRow(ReadOnlySpan<byte> row)
    {
        if (BinaryPrimitives.ReadUInt16LittleEndian(row) != AfInet
            || BinaryPrimitives.ReadInt32LittleEndian(row[StateOffset..]) < NlNeighborStateProbe
            || BinaryPrimitives.ReadUInt32LittleEndian(row[MacLengthOffset..]) != 6)
        {
            return null;
        }

        var mac = row.Slice(MacOffset, 6);
        if (!mac.ContainsAnyExcept((byte)0x00) || !mac.ContainsAnyExcept((byte)0xFF))
        {
            return null;
        }

        var address = BinaryPrimitives.ReadUInt32BigEndian(row[AddressOffset..]);
        return (address, BitConverter.ToString(mac.ToArray()));
    }

    [LibraryImport("iphlpapi.dll")]
    [SupportedOSPlatform("windows")]
    private static partial int GetIpNetTable2(ushort family, out IntPtr table);

    [LibraryImport("iphlpapi.dll")]
    [SupportedOSPlatform("windows")]
    private static partial void FreeMibTable(IntPtr memory);
}
