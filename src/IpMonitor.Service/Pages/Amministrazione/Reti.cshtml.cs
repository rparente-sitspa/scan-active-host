using IpMonitor.Core.Data;
using IpMonitor.Core.Networking;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Pages.Amministrazione;

public sealed record NetworkRow(int Id, string Nome, string Cidr, string? Descrizione, bool Attiva, bool CollegataAlServer, int Ip);

/// <summary>Gestione delle reti (spec amministrazione). Solo amministratori: vedi la cartella.</summary>
public sealed class RetiModel(NetworkService networks, IpMonitorDbContext db) : PageModel
{
    public List<NetworkRow> Elenco { get; private set; } = [];

    /// <summary>Rete in modifica nel modulo; null per una rete nuova.</summary>
    [BindProperty]
    public int? Id { get; set; }

    [BindProperty]
    public string? Nome { get; set; }

    [BindProperty]
    public string? Cidr { get; set; }

    [BindProperty]
    public string? Descrizione { get; set; }

    /// <summary>Errori accanto ai campi, per nome del campo.</summary>
    public Dictionary<string, string> Errori { get; } = [];

    public async Task<IActionResult> OnGetAsync(int? modifica, CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
        if (modifica is { } id)
        {
            if (Elenco.Find(n => n.Id == id) is not { } rete)
            {
                return NotFound();
            }

            (Id, Nome, Cidr, Descrizione) = (rete.Id, rete.Nome, rete.Cidr, rete.Descrizione);
        }

        return Page();
    }

    public async Task<IActionResult> OnPostSalvaAsync(CancellationToken cancellationToken)
    {
        try
        {
            var rete = Id is { } id
                ? await networks.UpdateAsync(id, Nome, Cidr, Descrizione, cancellationToken)
                : await networks.AddAsync(Nome, Cidr, Descrizione, cancellationToken);
            TempData["Messaggio"] = Id is null
                ? $"Rete {rete.Nome} aggiunta: sarà scansionata dal prossimo ciclo."
                : $"Rete {rete.Nome} modificata.";
            return RedirectToPage();
        }
        catch (NetworkValidationException ex)
        {
            Errori[ex.Field?.ToString() ?? string.Empty] = ex.Message;
            await LoadAsync(cancellationToken);
            return Page();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    public async Task<IActionResult> OnPostAttivaAsync(int id, bool attiva, CancellationToken cancellationToken)
    {
        try
        {
            await networks.SetActiveAsync(id, attiva, cancellationToken);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        var nome = await db.Networks.Where(n => n.Id == id).Select(n => n.Nome).SingleAsync(cancellationToken);
        TempData["Messaggio"] = attiva
            ? $"Rete {nome} riattivata: sarà scansionata dal prossimo ciclo."
            : $"Rete {nome} disattivata: non viene più scansionata, ma i suoi IP restano nell'elenco.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var conteggi = await db.IpAddresses.AsNoTracking()
            .GroupBy(i => i.NetworkId)
            .Select(g => new { NetworkId = g.Key, Ip = g.Count() })
            .ToDictionaryAsync(g => g.NetworkId, g => g.Ip, cancellationToken);

        var reti = await db.Networks.AsNoTracking().OrderBy(n => n.Nome).ToListAsync(cancellationToken);
        Elenco = reti.ConvertAll(n => new NetworkRow(n.Id, n.Nome, n.Cidr, n.Descrizione, n.Attiva, n.CollegataAlServer, conteggi.GetValueOrDefault(n.Id)));
    }
}
