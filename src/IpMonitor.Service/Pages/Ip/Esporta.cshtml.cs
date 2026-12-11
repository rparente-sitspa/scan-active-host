using IpMonitor.Core.Inventory;
using IpMonitor.Core.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Ip;

/// <summary>La vista corrente dell'elenco in CSV: stesso filtro, stesse righe, stesse colonne, stesso ordine.</summary>
public sealed class EsportaModel(IpListService list, ServerTime time) : PageModel
{
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var risultato = await list.LoadAsync(Filters.FromQuery(Request.Query), cancellationToken);
        return File(IpListColumns.ToCsv(risultato.Rows, time), "text/csv; charset=utf-8", IpListColumns.ExportFileName(time));
    }
}
