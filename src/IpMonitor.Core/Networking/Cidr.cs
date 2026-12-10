using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace IpMonitor.Core.Networking;

/// <summary>Una rete IPv4 in notazione CIDR, sempre normalizzata all'indirizzo di rete.</summary>
public readonly record struct Cidr
{
    private Cidr(uint network, int prefix)
    {
        Network = network;
        Prefix = prefix;
    }

    public uint Network { get; }

    public int Prefix { get; }

    private uint Mask => Prefix == 0 ? 0u : uint.MaxValue << (32 - Prefix);

    /// <summary>Ultimo indirizzo della rete (broadcast per le reti fino a /30).</summary>
    public uint Last => Network | ~Mask;

    /// <summary>Numero di indirizzi host: esclusi rete e broadcast fino a /30, tutti per /31 e /32.</summary>
    public long HostCount => Prefix switch
    {
        32 => 1,
        31 => 2,
        _ => (1L << (32 - Prefix)) - 2,
    };

    public static bool TryParse([NotNullWhen(true)] string? text, out Cidr cidr)
    {
        cidr = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Trim().Split('/');
        if (parts.Length > 2 || !Ipv4.TryParse(parts[0], out var address))
        {
            return false;
        }

        var prefix = 32;
        if (parts.Length == 2)
        {
            var prefixText = parts[1];
            if (prefixText.Length is < 1 or > 2 || !prefixText.All(char.IsAsciiDigit))
            {
                return false;
            }

            prefix = int.Parse(prefixText, CultureInfo.InvariantCulture);
            if (prefix > 32)
            {
                return false;
            }
        }

        var mask = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
        cidr = new Cidr(address & mask, prefix);
        return true;
    }

    public static Cidr Parse(string? text) =>
        TryParse(text, out var cidr)
            ? cidr
            : throw new FormatException($"CIDR non valido: {text}. Usa il formato IPv4 a.b.c.d/prefisso, per esempio 10.100.2.0/24.");

    /// <summary>Gli indirizzi host in ordine crescente.</summary>
    public IEnumerable<uint> Hosts()
    {
        var first = Prefix <= 30 ? Network + 1 : Network;
        var last = Prefix <= 30 ? Last - 1 : Last;
        for (var address = (long)first; address <= last; address++)
        {
            yield return (uint)address;
        }
    }

    public bool Contains(uint address) => (address & Mask) == Network;

    public bool Overlaps(Cidr other) => Network <= other.Last && other.Network <= Last;

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Ipv4.Format(Network)}/{Prefix}");
}
