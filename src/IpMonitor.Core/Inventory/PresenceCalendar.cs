using System.Globalization;
using IpMonitor.Core.Web;

namespace IpMonitor.Core.Inventory;

public enum PresenceKind
{
    /// <summary>Almeno una risposta.</summary>
    Presente,

    /// <summary>Scansionato senza risposte.</summary>
    Assente,

    /// <summary>Nessuna scansione quel giorno: servizio fermo, rete disattivata o IP non ancora creato.</summary>
    NonScansionato,
}

public sealed record PresenceDay(DateOnly Data, int Scansioni, int Risposte)
{
    public PresenceKind Tipo => Scansioni == 0 ? PresenceKind.NonScansionato : Risposte > 0 ? PresenceKind.Presente : PresenceKind.Assente;

    /// <summary>Classe CSS della cella: presente, assente o non-scansionato.</summary>
    public string Classe => Tipo switch
    {
        PresenceKind.Presente => "presente",
        PresenceKind.Assente => "assente",
        _ => "non-scansionato",
    };

    /// <summary>Testo della cella, ad esempio "07/12/2026: 8 risposte su 24 scansioni".</summary>
    public string Descrizione => Tipo == PresenceKind.NonScansionato
        ? $"{ServerTime.FormatDay(Data)}: non scansionato"
        : string.Create(
            CultureInfo.InvariantCulture,
            $"{ServerTime.FormatDay(Data)}: {Risposte} {(Risposte == 1 ? "risposta" : "risposte")} su {Scansioni} {(Scansioni == 1 ? "scansione" : "scansioni")}");
}

/// <summary>
/// Calendario di presenza (design D12): gli ultimi 180 giorni, oggi compreso, da disporre in colonne
/// di una settimana da lunedì a domenica. Un giorno senza riga in daily_presence non è stato scansionato.
/// </summary>
public sealed record PresenceCalendar(IReadOnlyList<PresenceDay> Giorni, int CelleVuoteIniziali)
{
    public const int Days = 180;

    public static PresenceCalendar Build(DateOnly today, IEnumerable<(DateOnly Data, int Scansioni, int Risposte)> presence)
    {
        ArgumentNullException.ThrowIfNull(presence);

        var first = today.AddDays(-(Days - 1));
        var byDay = presence
            .Where(p => p.Data >= first && p.Data <= today)
            .ToDictionary(p => p.Data);

        var days = Enumerable.Range(0, Days)
            .Select(i => first.AddDays(i))
            .Select(d => byDay.TryGetValue(d, out var p) ? new PresenceDay(d, p.Scansioni, p.Risposte) : new PresenceDay(d, 0, 0))
            .ToList();

        // DayOfWeek parte dalla domenica (0): lunedì diventa 0, domenica 6.
        var blanks = ((int)first.DayOfWeek + 6) % 7;
        return new PresenceCalendar(days, blanks);
    }
}
