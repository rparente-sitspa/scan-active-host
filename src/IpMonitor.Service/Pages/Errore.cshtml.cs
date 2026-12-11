using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages;

/// <summary>Pagina mostrata per 403, 404 e altri errori (status code pages).</summary>
[AllowAnonymous]
public sealed class ErroreModel : PageModel
{
    public string Titolo { get; private set; } = "Errore";

    public string Spiegazione { get; private set; } = "Si è verificato un errore.";

    public void OnGet(int codice)
    {
        (Titolo, Spiegazione) = codice switch
        {
            403 => ("Accesso negato", "Questa pagina è riservata agli amministratori."),
            404 => ("Pagina non trovata", "La pagina o l'elemento richiesto non esiste."),
            _ => ("Errore", "Si è verificato un errore. Riprova più tardi."),
        };
    }
}
