using IpMonitor.Core.Data;
using IpMonitor.Core.Networking;
using IpMonitor.Service.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Pages.Reti;

/// <summary>Modifica di nome, CIDR e descrizione di una rete (spec amministrazione). Solo amministratori.</summary>
[Authorize(Policy = WebSetup.AdminPolicy)]
public sealed class ModificaModel(NetworkService networks, IpMonitorDbContext db) : NetworkFormModel
{
    [FromRoute]
    public int Id { get; set; }

    public string NomeAttuale { get; private set; } = string.Empty;

    public override string Salva => "Salva le modifiche";

    public override string Annulla => $"/reti/{Id}";

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (await db.Networks.AsNoTracking().SingleOrDefaultAsync(n => n.Id == Id, cancellationToken) is not { } rete)
        {
            return NotFound();
        }

        (NomeAttuale, Nome, Cidr, Descrizione) = (rete.Nome, rete.Nome, rete.Cidr, rete.Descrizione);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        try
        {
            var rete = await networks.UpdateAsync(Id, Nome, Cidr, Descrizione, cancellationToken);
            TempData["Messaggio"] = $"Rete {rete.Nome} modificata.";
            return Redirect($"/reti/{Id}");
        }
        catch (NetworkValidationException ex)
        {
            ShowError(ex);
            NomeAttuale = await db.Networks.Where(n => n.Id == Id).Select(n => n.Nome).SingleAsync(cancellationToken);
            return Page();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }
}
