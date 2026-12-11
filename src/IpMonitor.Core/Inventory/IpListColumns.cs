using System.Globalization;
using IpMonitor.Core.Web;

namespace IpMonitor.Core.Inventory;

/// <param name="Titolo">Intestazione della colonna, uguale nella pagina e nel CSV.</param>
/// <param name="Ordina">Ordinamento che si ottiene cliccando l'intestazione.</param>
public sealed record IpListColumn(string Titolo, IpListSort Ordina);

/// <summary>Le colonne dell'elenco IP: una sola definizione per la tabella HTML e per il CSV (design D4).</summary>
public static class IpListColumns
{
    public const string NeverSeen = "mai visto";

    public const string NotAvailable = "n.d.";

    public static IReadOnlyList<IpListColumn> All { get; } =
    [
        new("Indirizzo", IpListSort.Indirizzo),
        new("Rete", IpListSort.Rete),
        new("Nome", IpListSort.Nome),
        new("MAC", IpListSort.Mac),
        new("Ultimo collegamento", IpListSort.UltimoVisto),
        new("Giorni fa", IpListSort.GiorniFa),
        new("Giorni di presenza", IpListSort.Presenza),
        new("Tasso di risposta", IpListSort.Tasso),
        new("Stato", IpListSort.Stato),
    ];

    /// <summary>I testi di una riga, nell'ordine di <see cref="All"/>. Un valore mancante non è mai uno zero.</summary>
    public static IReadOnlyList<string> Values(IpRow row, ServerTime time)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(time);

        return
        [
            row.Indirizzo,
            row.Rete,
            row.Nome ?? string.Empty,
            row.Mac ?? string.Empty,
            row.UltimoVisto is null ? NeverSeen : time.Format(row.UltimoVisto),
            row.GiorniFa?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            Presence(row),
            Rate(row.Tasso),
            IpStates.Label(row.Stato),
        ];
    }

    public static string Presence(IpRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.GiorniScansionati == 0
            ? NotAvailable
            : string.Create(CultureInfo.InvariantCulture, $"{row.GiorniPresenza} su {row.GiorniScansionati}");
    }

    public static string Rate(double? percent) =>
        percent is { } p ? string.Create(CultureInfo.InvariantCulture, $"{Math.Round(p, MidpointRounding.AwayFromZero):0}%") : NotAvailable;

    /// <summary>Posizione del nome tra le colonne: nel CSV gli segue la colonna "Nome DNS".</summary>
    private static readonly int s_nameIndex = All.ToList().FindIndex(c => c.Ordina == IpListSort.Nome);

    /// <summary>Le colonne della pagina più "Nome DNS" dopo il nome, perché il nome impostato a mano può nasconderlo.</summary>
    public static byte[] ToCsv(IEnumerable<IpRow> rows, ServerTime time)
    {
        List<string> headers = [.. All.Select(c => c.Titolo)];
        headers.Insert(s_nameIndex + 1, "Nome DNS");
        return CsvWriter.Write(headers, rows.Select(r =>
        {
            List<string> values = [.. Values(r, time)];
            values.Insert(s_nameIndex + 1, r.NomeDns ?? string.Empty);
            return (IReadOnlyList<string>)values;
        }));
    }

    /// <summary>Nome del file esportato, con data e ora del server: ip-monitor-AAAAMMGG-HHmm.csv.</summary>
    public static string ExportFileName(ServerTime time)
    {
        ArgumentNullException.ThrowIfNull(time);
        return string.Create(CultureInfo.InvariantCulture, $"ip-monitor-{time.ToLocal(time.NowUtc):yyyyMMdd-HHmm}.csv");
    }
}
