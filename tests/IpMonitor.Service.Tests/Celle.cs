using System.Net;
using System.Text.RegularExpressions;

namespace IpMonitor.Service.Tests;

/// <summary>Il testo delle celle di una riga di tabella, per confrontare una riga senza dipendere dal markup.</summary>
public static partial class Celle
{
    /// <summary>Le celle della prima riga <c>tr</c> che contiene <paramref name="testo"/>, senza tag e spazi superflui.</summary>
    public static List<string> DellaRiga(string html, string testo)
    {
        var riga = Riga().Matches(html).Select(m => m.Value).FirstOrDefault(r => r.Contains(testo, StringComparison.Ordinal));
        Assert.True(riga is not null, $"Nessuna riga con {testo}");
        return [.. Cella().Matches(riga).Select(m => WebUtility.HtmlDecode(Spazi().Replace(Tag().Replace(m.Groups[1].Value, " "), " ").Trim()))];
    }

    [GeneratedRegex("<tr[\\s>].*?</tr>", RegexOptions.Singleline)]
    private static partial Regex Riga();

    [GeneratedRegex("<td[^>]*>(.*?)</td>", RegexOptions.Singleline)]
    private static partial Regex Cella();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex("\\s+")]
    private static partial Regex Spazi();
}
