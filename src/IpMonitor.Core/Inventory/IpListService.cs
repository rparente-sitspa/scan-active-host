using IpMonitor.Core.Data;
using IpMonitor.Core.Metrics;
using IpMonitor.Core.Settings;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Inventory;

/// <summary>Una riga dell'elenco IP: dati raccolti, metriche e stato manuale.</summary>
public sealed record IpRow
{
    public required int Id { get; init; }

    public required string Indirizzo { get; init; }

    public required long IndirizzoNum { get; init; }

    public required int NetworkId { get; init; }

    public required string Rete { get; init; }

    public required bool ReteAttiva { get; init; }

    /// <summary>Il nome mostrato: quello impostato a mano, se c'è, altrimenti il nome DNS corrente.</summary>
    public string? Nome { get; init; }

    /// <summary>Il nome DNS corrente, anche quando è nascosto da un nome impostato a mano.</summary>
    public string? NomeDns { get; init; }

    public string? Mac { get; init; }

    /// <summary>Ultimo ping riuscito (UTC); null se mai visto.</summary>
    public DateTime? UltimoVisto { get; init; }

    /// <summary>Giorni di calendario, nel fuso del server, dall'ultimo ping riuscito; null se mai visto.</summary>
    public int? GiorniFa { get; init; }

    public int GiorniPresenza { get; init; }

    public int GiorniScansionati { get; init; }

    /// <summary>Tasso di risposta in percentuale; null se l'IP non è stato scansionato nella finestra.</summary>
    public double? Tasso { get; init; }

    public IpState? Stato { get; init; }

    /// <summary>Giorni della finestra delle metriche della rete dell'IP.</summary>
    public int WindowDays { get; init; }
}

/// <param name="Rows">Le righe che soddisfano il filtro, nell'ordine richiesto.</param>
/// <param name="Total">Tutti gli IP raccolti, prima dei filtri.</param>
/// <param name="WindowDays">
/// Giorni della finestra delle metriche delle reti filtrate (tutte, senza filtro di rete); null se le reti hanno finestre diverse.
/// </param>
public sealed record IpListResult(IReadOnlyList<IpRow> Rows, int Total, int? WindowDays);

/// <summary>Elenco degli IP: carica tutte le righe, poi filtra e ordina in memoria (design D2).</summary>
public sealed class IpListService(IpMonitorDbContext db, MetricsService metrics, SettingsService settings)
{
    public async Task<IpListResult> LoadAsync(IpListFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var (rows, windows, defaultWindow) = await LoadCoreAsync(cancellationToken).ConfigureAwait(false);

        var filtered = filter.Reti.Count > 0 ? filter.Reti.Where(windows.ContainsKey).Select(id => windows[id]) : windows.Values;
        var distinct = filtered.Distinct().ToList();
        int? windowDays = distinct.Count switch
        {
            0 => defaultWindow,
            1 => distinct[0],
            _ => null,
        };

        return new IpListResult(Apply(rows, filter), rows.Count, windowDays);
    }

    /// <summary>Tutte le righe, senza filtri.</summary>
    public async Task<IReadOnlyList<IpRow>> LoadAllAsync(CancellationToken cancellationToken = default) =>
        (await LoadCoreAsync(cancellationToken).ConfigureAwait(false)).Rows;

    private async Task<(IReadOnlyList<IpRow> Rows, Dictionary<int, int> Windows, int DefaultWindow)> LoadCoreAsync(CancellationToken cancellationToken)
    {
        var defaultWindow = (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).MetricsWindowDays;
        var windows = (await settings.LoadForNetworksAsync(cancellationToken).ConfigureAwait(false))
            .ToDictionary(kv => kv.Key, kv => kv.Value.MetricsWindowDays);
        var byIp = await metrics.LoadAllAsync(windows, cancellationToken).ConfigureAwait(false);

        var manual = await db.IpStatuses.AsNoTracking()
            .Where(s => s.Stato != null || s.Nome != null)
            .ToDictionaryAsync(s => s.IpId, s => (s.Stato, s.Nome), cancellationToken)
            .ConfigureAwait(false);

        var ips = await db.IpAddresses.AsNoTracking()
            .Select(i => new
            {
                i.Id,
                i.Indirizzo,
                i.IndirizzoNum,
                i.NetworkId,
                Rete = i.Network!.Nome,
                ReteAttiva = i.Network.Attiva,
                i.HostnameCorrente,
                i.Mac,
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var rows = ips.Select(i =>
        {
            var m = byIp[i.Id];
            var (stato, nome) = manual.GetValueOrDefault(i.Id);
            return new IpRow
            {
                Id = i.Id,
                Indirizzo = i.Indirizzo,
                IndirizzoNum = i.IndirizzoNum,
                NetworkId = i.NetworkId,
                Rete = i.Rete,
                ReteAttiva = i.ReteAttiva,
                Nome = nome ?? i.HostnameCorrente,
                NomeDns = i.HostnameCorrente,
                Mac = i.Mac,
                UltimoVisto = m.LastSeen,
                GiorniFa = m.DaysSinceLastSeen,
                GiorniPresenza = m.PresenceDays,
                GiorniScansionati = m.ScannedDays,
                Tasso = m.ResponseRatePercent,
                Stato = stato,
                WindowDays = windows[i.NetworkId],
            };
        }).ToList();

        return (rows, windows, defaultWindow);
    }

    /// <summary>Le righe che soddisfano tutti i filtri attivi, ordinate come chiede il filtro.</summary>
    public static IReadOnlyList<IpRow> Apply(IReadOnlyList<IpRow> rows, IpListFilter filter)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(filter);

        IEnumerable<IpRow> result = rows;

        if (filter.Reti.Count > 0)
        {
            var reti = filter.Reti.ToHashSet();
            result = result.Where(r => reti.Contains(r.NetworkId));
        }

        result = (filter.Visto, filter.Giorni) switch
        {
            (SeenFilter.Mai, _) => result.Where(r => r.GiorniFa is null),
            (SeenFilter.Entro, { } n) => result.Where(r => r.GiorniFa <= n),
            (SeenFilter.Oltre, { } n) => result.Where(r => r.GiorniFa > n),
            _ => result,
        };

        if (filter.PresenzaSotto is { } sotto)
        {
            result = result.Where(r => r.GiorniPresenza < sotto);
        }

        if (filter.Testo is { } testo)
        {
            var macText = MacKey(testo);
            result = result.Where(r =>
                r.Indirizzo.Contains(testo, StringComparison.OrdinalIgnoreCase)
                || (r.Nome?.Contains(testo, StringComparison.OrdinalIgnoreCase) ?? false)
                || (r.NomeDns?.Contains(testo, StringComparison.OrdinalIgnoreCase) ?? false)
                || (macText.Length > 0 && r.Mac is not null && MacKey(r.Mac).Contains(macText, StringComparison.Ordinal)));
        }

        if (filter.SenzaNome)
        {
            result = result.Where(r => string.IsNullOrEmpty(r.Nome));
        }

        if (filter.NomeDuplicato)
        {
            // Il conteggio è su tutti gli IP, non solo su quelli già filtrati: un nome è duplicato anche se l'altro IP è in un'altra rete.
            var duplicati = rows
                .Where(r => !string.IsNullOrEmpty(r.Nome))
                .GroupBy(r => r.Nome!, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            result = result.Where(r => r.Nome is not null && duplicati.Contains(r.Nome));
        }

        if (filter.Stati.Count > 0)
        {
            var stati = filter.Stati.Select(s => s.State).ToHashSet();
            result = result.Where(r => stati.Contains(r.Stato));
        }

        return Sort(result, filter.Ordina, filter.Decrescente);
    }

    private static List<IpRow> Sort(IEnumerable<IpRow> rows, IpListSort column, bool descending)
    {
        // I valori mancanti (giorni fa di un mai visto, n.d., senza nome) valgono più di qualsiasi valore: in fondo in
        // ordine crescente, in cima in ordine decrescente. "Nessuno stato" viene invece per primo, come nei filtri.
        var ordered = column switch
        {
            IpListSort.Rete => By(rows, r => r.Rete, StringComparer.CurrentCultureIgnoreCase, descending),
            IpListSort.Nome => ByNullable(rows, r => r.Nome, StringComparer.OrdinalIgnoreCase, descending),
            IpListSort.Mac => ByNullable(rows, r => r.Mac, StringComparer.OrdinalIgnoreCase, descending),
            // Mai visto è il collegamento più vecchio: viene prima, coerente con "giorni fa" decrescente.
            IpListSort.UltimoVisto => By(rows, r => r.UltimoVisto, Comparer<DateTime?>.Default, descending),
            IpListSort.GiorniFa => ByNullable(rows, r => r.GiorniFa, Comparer<int?>.Default, descending),
            IpListSort.Presenza => By(rows, r => r.GiorniPresenza, Comparer<int>.Default, descending),
            IpListSort.Tasso => ByNullable(rows, r => r.Tasso, Comparer<double?>.Default, descending),
            IpListSort.Stato => By(rows, r => r.Stato is { } s ? (int)s : -1, Comparer<int>.Default, descending),
            _ => null,
        };

        return ordered is null
            ? [.. descending ? rows.OrderByDescending(r => r.IndirizzoNum) : rows.OrderBy(r => r.IndirizzoNum)]
            : [.. ordered.ThenBy(r => r.IndirizzoNum)];
    }

    private static IOrderedEnumerable<IpRow> By<T>(IEnumerable<IpRow> rows, Func<IpRow, T> key, IComparer<T> comparer, bool descending) =>
        descending ? rows.OrderByDescending(key, comparer) : rows.OrderBy(key, comparer);

    /// <summary>Ordina mettendo i null dopo ogni valore in senso crescente.</summary>
    private static IOrderedEnumerable<IpRow> ByNullable<T>(IEnumerable<IpRow> rows, Func<IpRow, T> key, IComparer<T> comparer, bool descending)
    {
        var missingLast = descending ? rows.OrderByDescending(r => key(r) is null) : rows.OrderBy(r => key(r) is null);
        return descending ? missingLast.ThenByDescending(key, comparer) : missingLast.ThenBy(key, comparer);
    }

    /// <summary>Il MAC senza separatori e in maiuscolo, per confrontare "00:11:22" con "00-11-22".</summary>
    private static string MacKey(string text) =>
        string.Concat(text.Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();
}
