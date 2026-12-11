using System.Globalization;
using System.Text;
using IpMonitor.Core.Data;

namespace IpMonitor.Core.Inventory;

/// <summary>Filtro sull'ultimo collegamento (spec elenco-ip).</summary>
public enum SeenFilter
{
    /// <summary>Visto negli ultimi N giorni, N compreso.</summary>
    Entro,

    /// <summary>Non visto da più di N giorni; esclude i mai visti.</summary>
    Oltre,

    /// <summary>Mai visto.</summary>
    Mai,
}

/// <summary>Colonne ordinabili dell'elenco.</summary>
public enum IpListSort
{
    Indirizzo,
    Rete,
    Nome,
    Mac,
    UltimoVisto,
    GiorniFa,
    Presenza,
    Tasso,
    Stato,
}

/// <summary>Uno stato manuale da filtrare, oppure "nessuno stato".</summary>
public readonly record struct StatusFilter(IpState? State)
{
    public static readonly StatusFilter Nessuno = new(null);

    public static StatusFilter Of(IpState state) => new(state);

    public string QueryValue => State is { } s ? IpStates.Code(s) : "nessuno";

    public static bool TryParse(string? value, out StatusFilter filter)
    {
        filter = Nessuno;
        if (value == "nessuno")
        {
            return true;
        }

        if (IpStates.TryParseCode(value, out var state))
        {
            filter = Of(state);
            return true;
        }

        return false;
    }
}

/// <summary>
/// Filtri e ordinamento dell'elenco IP, salvati nell'indirizzo della pagina (design D3).
/// Un valore non valido viene ignorato, non causa un errore.
/// </summary>
public sealed record IpListFilter
{
    public const int MaxTextLength = 100;

    public static readonly IpListFilter Empty = new();

    private static readonly Dictionary<IpListSort, string> s_sortNames = new()
    {
        [IpListSort.Indirizzo] = "indirizzo",
        [IpListSort.Rete] = "rete",
        [IpListSort.Nome] = "nome",
        [IpListSort.Mac] = "mac",
        [IpListSort.UltimoVisto] = "ultimo_visto",
        [IpListSort.GiorniFa] = "giorni_fa",
        [IpListSort.Presenza] = "presenza",
        [IpListSort.Tasso] = "tasso",
        [IpListSort.Stato] = "stato",
    };

    public IReadOnlyList<int> Reti { get; init; } = [];

    public SeenFilter? Visto { get; init; }

    /// <summary>Il N del filtro <see cref="Visto"/> Entro e Oltre.</summary>
    public int? Giorni { get; init; }

    public int? PresenzaSotto { get; init; }

    public string? Testo { get; init; }

    public bool SenzaNome { get; init; }

    public bool NomeDuplicato { get; init; }

    public IReadOnlyList<StatusFilter> Stati { get; init; } = [];

    public IpListSort Ordina { get; init; } = IpListSort.Indirizzo;

    public bool Decrescente { get; init; }

    public bool HasFilters => Reti.Count > 0 || Visto is not null || PresenzaSotto is not null || Testo is not null || SenzaNome || NomeDuplicato || Stati.Count > 0;

    public static IpListFilter Parse(IEnumerable<KeyValuePair<string, string?>> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var values = query.Where(p => p.Value is not null).ToLookup(p => p.Key, p => p.Value!, StringComparer.Ordinal);

        string? Single(string key) => values[key].FirstOrDefault();
        int? Int(string key, int min, int max) =>
            int.TryParse(Single(key), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= min && n <= max ? n : null;
        bool Flag(string key) => Single(key) is "1" or "true";

        var reti = values["rete"]
            .Select(v => int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : 0)
            .Where(id => id > 0).Distinct().ToList();

        SeenFilter? visto = Single("visto") switch
        {
            "entro" => SeenFilter.Entro,
            "oltre" => SeenFilter.Oltre,
            "mai" => SeenFilter.Mai,
            _ => null,
        };
        int? giorni = visto is SeenFilter.Entro or SeenFilter.Oltre ? Int("giorni", 0, 36_500) : null;
        if (giorni is null && visto is not SeenFilter.Mai)
        {
            visto = null;
        }

        var testo = Single("q")?.Trim();
        if (string.IsNullOrEmpty(testo))
        {
            testo = null;
        }
        else if (testo.Length > MaxTextLength)
        {
            testo = testo[..MaxTextLength];
        }

        var stati = new List<StatusFilter>();
        foreach (var value in values["stato"])
        {
            if (StatusFilter.TryParse(value, out var stato) && !stati.Contains(stato))
            {
                stati.Add(stato);
            }
        }

        var ordina = s_sortNames.FirstOrDefault(p => p.Value == Single("ordina"));

        return new IpListFilter
        {
            Reti = reti,
            Visto = visto,
            Giorni = giorni,
            PresenzaSotto = Int("presenza_sotto", 1, 366),
            Testo = testo,
            SenzaNome = Flag("senza_nome"),
            NomeDuplicato = Flag("nome_duplicato"),
            Stati = stati,
            Ordina = ordina.Value is null ? IpListSort.Indirizzo : ordina.Key,
            Decrescente = Single("verso") == "desc",
        };
    }

    /// <summary>La query string, senza "?", con i soli parametri diversi dal predefinito.</summary>
    public string ToQuery()
    {
        var parts = new List<string>();
        void Add(string key, string value) => parts.Add(key + "=" + Uri.EscapeDataString(value));

        foreach (var rete in Reti)
        {
            Add("rete", rete.ToString(CultureInfo.InvariantCulture));
        }

        if (Visto is { } visto)
        {
            Add("visto", visto.ToString().ToLowerInvariant());
            if (Giorni is { } giorni && visto != SeenFilter.Mai)
            {
                Add("giorni", giorni.ToString(CultureInfo.InvariantCulture));
            }
        }

        if (PresenzaSotto is { } presenza)
        {
            Add("presenza_sotto", presenza.ToString(CultureInfo.InvariantCulture));
        }

        if (Testo is not null)
        {
            Add("q", Testo);
        }

        if (SenzaNome)
        {
            Add("senza_nome", "1");
        }

        if (NomeDuplicato)
        {
            Add("nome_duplicato", "1");
        }

        foreach (var stato in Stati)
        {
            Add("stato", stato.QueryValue);
        }

        if (Ordina != IpListSort.Indirizzo || Decrescente)
        {
            Add("ordina", s_sortNames[Ordina]);
        }

        if (Decrescente)
        {
            Add("verso", "desc");
        }

        return string.Join('&', parts);
    }

    /// <summary>Il valore del parametro <c>ordina</c> per <paramref name="column"/>, ad esempio "giorni_fa".</summary>
    public static string SortName(IpListSort column) => s_sortNames[column];

    /// <summary>Il filtro ordinato per <paramref name="column"/>: se lo era già, con il verso invertito.</summary>
    public IpListFilter SortedBy(IpListSort column) =>
        this with { Ordina = column, Decrescente = Ordina == column && !Decrescente };

    public bool Equals(IpListFilter? other) =>
        other is not null
        && Reti.SequenceEqual(other.Reti)
        && Visto == other.Visto
        && Giorni == other.Giorni
        && PresenzaSotto == other.PresenzaSotto
        && Testo == other.Testo
        && SenzaNome == other.SenzaNome
        && NomeDuplicato == other.NomeDuplicato
        && Stati.SequenceEqual(other.Stati)
        && Ordina == other.Ordina
        && Decrescente == other.Decrescente;

    public override int GetHashCode() => HashCode.Combine(Reti.Count, Visto, Giorni, PresenzaSotto, Testo, Stati.Count, Ordina, Decrescente);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(ToQuery());
        return true;
    }
}
