using IpMonitor.Core.Networking;
using IpMonitor.Core.Settings;
using Microsoft.AspNetCore.Mvc;

namespace IpMonitor.Service.Pages.Amministrazione.Reti;

/// <summary>Aggiunta di una rete con i suoi parametri (spec amministrazione). Solo amministratori: vedi la cartella.</summary>
public sealed class NuovaModel(NetworkService networks, SettingsService settings) : NetworkFormModel(settings)
{
    public override string Salva => "Aggiungi la rete";

    public Task OnGetAsync(CancellationToken cancellationToken) => LoadDefaultsAsync(cancellationToken);

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (ReadParameters() is { } parameters)
        {
            try
            {
                var rete = await networks.AddAsync(Nome, Cidr, Descrizione, parameters, cancellationToken);
                TempData["Messaggio"] = $"Rete {rete.Nome} aggiunta: sarà scansionata entro un minuto.";
                return Redirect("/impostazioni");
            }
            catch (NetworkValidationException ex)
            {
                ShowError(ex);
            }
        }

        await LoadDefaultsAsync(cancellationToken);
        return Page();
    }
}
