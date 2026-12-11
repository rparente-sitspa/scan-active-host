using IpMonitor.Core.Networking;
using IpMonitor.Service.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IpMonitor.Service.Pages.Reti;

/// <summary>Aggiunta di una rete (spec amministrazione). Solo amministratori.</summary>
[Authorize(Policy = WebSetup.AdminPolicy)]
public sealed class NuovaModel(NetworkService networks) : NetworkFormModel
{
    public override string Salva => "Aggiungi la rete";

    public override string Annulla => "/reti";

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        try
        {
            var rete = await networks.AddAsync(Nome, Cidr, Descrizione, cancellationToken);
            TempData["Messaggio"] = $"Rete {rete.Nome} aggiunta: sarà scansionata dal prossimo ciclo.";
            return Redirect($"/reti/{rete.Id}");
        }
        catch (NetworkValidationException ex)
        {
            ShowError(ex);
            return Page();
        }
    }
}
