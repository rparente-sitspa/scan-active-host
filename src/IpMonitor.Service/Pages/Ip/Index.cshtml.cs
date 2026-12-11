using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Pages.Ip;

public sealed class IndexModel(IpListService list, IpMonitorDbContext db) : PageModel
{
    public IpListFilter Filtro { get; private set; } = IpListFilter.Empty;

    public IpListResult Risultato { get; private set; } = new([], 0, 30);

    public IReadOnlyList<(int Id, string Nome)> Reti { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Filtro = Filters.FromQuery(Request.Query);
        Risultato = await list.LoadAsync(Filtro, cancellationToken);
        Reti = (await db.Networks.AsNoTracking().OrderBy(n => n.Nome).Select(n => new { n.Id, n.Nome }).ToListAsync(cancellationToken))
            .Select(n => (n.Id, n.Nome))
            .ToList();
    }
}

/// <summary>Il filtro dell'elenco dalla query string, uguale per la pagina e per l'esportazione.</summary>
public static class Filters
{
    public static IpListFilter FromQuery(IQueryCollection query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return IpListFilter.Parse(query.SelectMany(p => p.Value.Select(v => new KeyValuePair<string, string?>(p.Key, v))));
    }

    /// <summary>Indirizzo di <paramref name="path"/> con il filtro, senza "?" se il filtro è vuoto.</summary>
    public static string Link(string path, IpListFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var query = filter.ToQuery();
        return query.Length == 0 ? path : $"{path}?{query}";
    }
}
