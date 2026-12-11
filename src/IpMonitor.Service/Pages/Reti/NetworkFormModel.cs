using IpMonitor.Core.Networking;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Reti;

/// <summary>I campi di una rete, comuni a Nuova rete e Modifica (spec amministrazione).</summary>
public abstract class NetworkFormModel : PageModel
{
    [BindProperty]
    public string? Nome { get; set; }

    [BindProperty]
    public string? Cidr { get; set; }

    [BindProperty]
    public string? Descrizione { get; set; }

    /// <summary>Errori accanto ai campi, per nome del campo; "" per un errore generale.</summary>
    public Dictionary<string, string> Errori { get; } = [];

    public abstract string Salva { get; }

    public abstract string Annulla { get; }

    protected void ShowError(NetworkValidationException ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        Errori[ex.Field?.ToString() ?? string.Empty] = ex.Message;
    }
}
