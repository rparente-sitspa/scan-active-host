using System.Text;

namespace IpMonitor.Core.Inventory;

/// <summary>
/// CSV per Excel in italiano (design D4): UTF-8 con BOM, separatore punto e virgola, righe CRLF,
/// virgolette solo dove servono e apostrofo davanti ai valori che Excel prenderebbe per formule.
/// </summary>
public static class CsvWriter
{
    private const char Separator = ';';

    private static readonly UTF8Encoding s_utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);

    public static byte[] Write(IReadOnlyList<string> header, IEnumerable<IReadOnlyList<string>> rows)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(rows);

        var text = new StringBuilder();
        AppendLine(text, header);
        foreach (var row in rows)
        {
            AppendLine(text, row);
        }

        return [.. s_utf8WithBom.GetPreamble(), .. s_utf8WithBom.GetBytes(text.ToString())];
    }

    /// <summary>Un valore pronto per la cella: neutralizzato contro la CSV injection (OWASP) e tra virgolette se serve.</summary>
    public static string Escape(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n')
        {
            value = "'" + value;
        }

        return value.AsSpan().IndexOfAny(";\"\r\n") >= 0
            ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : value;
    }

    private static void AppendLine(StringBuilder text, IReadOnlyList<string> values)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (i > 0)
            {
                text.Append(Separator);
            }

            text.Append(Escape(values[i]));
        }

        text.Append("\r\n");
    }
}
