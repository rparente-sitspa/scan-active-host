using IpMonitor.Core.Data;
using IpMonitor.Core.Networking;

namespace IpMonitor.Core.Inventory;

/// <summary>
/// IP usati e liberi di una rete (spec riepilogo-reti, design D16). Usato: stato "In uso", oppure visto
/// negli ultimi <see cref="UsedWithinDays"/> giorni senza lo stato "Liberato". Liberi: gli indirizzi host
/// del CIDR attuale meno gli usati. Gli IP raccolti fuori dal CIDR attuale non contano.
/// </summary>
public sealed record NetworkUsage(int Usati, int Liberi, long Indirizzi)
{
    public const int UsedWithinDays = 180;

    /// <summary>Quota di IP usati in percentuale, arrotondata all'intero.</summary>
    public int Percentuale => Indirizzi == 0 ? 0 : (int)Math.Round(100.0 * Usati / Indirizzi, MidpointRounding.AwayFromZero);

    public static bool IsUsed(IpRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Stato switch
        {
            IpState.InUso => true,
            IpState.Liberato => false,
            _ => row.GiorniFa <= UsedWithinDays,
        };
    }

    public static NetworkUsage Compute(int networkId, string cidrText, IEnumerable<IpRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var cidr = Cidr.Parse(cidrText);
        var usati = rows.Count(r => r.NetworkId == networkId && IsHost(cidr, (uint)r.IndirizzoNum) && IsUsed(r));
        return new NetworkUsage(usati, (int)(cidr.HostCount - usati), cidr.HostCount);
    }

    /// <summary>Un indirizzo host del CIDR, con la stessa regola dello scanner: rete e broadcast esclusi fino a /30.</summary>
    private static bool IsHost(Cidr cidr, uint address) =>
        cidr.Contains(address) && (cidr.Prefix >= 31 || (address != cidr.Network && address != cidr.Last));
}
