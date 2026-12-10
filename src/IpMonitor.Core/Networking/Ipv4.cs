using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace IpMonitor.Core.Networking;

/// <summary>Conversione rigorosa tra indirizzi IPv4 in notazione puntata e numeri a 32 bit.</summary>
public static class Ipv4
{
    /// <summary>
    /// Accetta solo quattro numeri decimali da 0 a 255 separati da punti.
    /// A differenza di <see cref="System.Net.IPAddress.TryParse(string?, out System.Net.IPAddress?)"/>
    /// rifiuta forme abbreviate come "10.1".
    /// </summary>
    public static bool TryParse([NotNullWhen(true)] string? text, out uint address)
    {
        address = 0;
        if (text is null)
        {
            return false;
        }

        var parts = text.Split('.');
        if (parts.Length != 4)
        {
            return false;
        }

        foreach (var part in parts)
        {
            if (part.Length is < 1 or > 3 || !part.All(char.IsAsciiDigit))
            {
                return false;
            }

            var value = int.Parse(part, CultureInfo.InvariantCulture);
            if (value > 255)
            {
                return false;
            }

            address = (address << 8) | (uint)value;
        }

        return true;
    }

    public static uint Parse(string text) =>
        TryParse(text, out var address)
            ? address
            : throw new FormatException($"Indirizzo IPv4 non valido: {text}");

    public static string Format(uint address) =>
        string.Create(CultureInfo.InvariantCulture, $"{address >> 24}.{(address >> 16) & 0xFF}.{(address >> 8) & 0xFF}.{address & 0xFF}");
}
