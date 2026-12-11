using IpMonitor.Core.Data;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Pages.Amministrazione.Reti;

/// <summary>Modifica di una rete e dei suoi parametri (spec amministrazione). Solo amministratori: vedi la cartella.</summary>
public sealed class ModificaModel(NetworkService networks, SettingsService settings, IpMonitorDbContext db) : NetworkFormModel(settings)
{
    [FromRoute]
    public int Id { get; set; }

    public string NomeAttuale { get; private set; } = string.Empty;

    public override string Salva => "Salva le modifiche";

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (await db.Networks.AsNoTracking().SingleOrDefaultAsync(n => n.Id == Id, cancellationToken) is not { } rete)
        {
            return NotFound();
        }

        (NomeAttuale, Nome, Cidr, Descrizione) = (rete.Nome, rete.Nome, rete.Cidr, rete.Descrizione);
        ShowParameters(NetworkParameters.Of(rete));
        await LoadDefaultsAsync(cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (await db.Networks.Where(n => n.Id == Id).Select(n => n.Nome).SingleOrDefaultAsync(cancellationToken) is not { } nome)
        {
            return NotFound();
        }

        NomeAttuale = nome;
        if (ReadParameters() is { } parameters)
        {
            try
            {
                var rete = await networks.UpdateAsync(Id, Nome, Cidr, Descrizione, parameters, cancellationToken);
                TempData["Messaggio"] = $"Rete {rete.Nome} modificata.";
                return Redirect("/impostazioni");
            }
            catch (NetworkValidationException ex)
            {
                ShowError(ex);
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }

        await LoadDefaultsAsync(cancellationToken);
        return Page();
    }
}
