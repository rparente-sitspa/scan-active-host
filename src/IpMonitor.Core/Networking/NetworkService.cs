using IpMonitor.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Networking;

/// <summary>Aggiunta, modifica, attivazione e disattivazione delle reti (spec gestione-reti).</summary>
public sealed class NetworkService(IpMonitorDbContext db, TimeProvider time)
{
    public async Task<Network> AddAsync(string? name, string? cidr, string? description, CancellationToken cancellationToken = default)
    {
        var normalized = NetworkRules.Validate(name, cidr, await ExistingAsync(cancellationToken).ConfigureAwait(false));

        var network = new Network
        {
            Nome = name!.Trim(),
            Cidr = normalized.ToString(),
            Descrizione = Clean(description),
            Attiva = true,
            CreataIl = time.GetUtcNow().UtcDateTime,
        };
        db.Networks.Add(network);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return network;
    }

    /// <summary>
    /// Modifica nome, CIDR e descrizione. Gli IP rimasti fuori dal nuovo CIDR restano nel database
    /// con il loro storico: semplicemente non vengono più scansionati.
    /// </summary>
    public async Task<Network> UpdateAsync(int id, string? name, string? cidr, string? description, CancellationToken cancellationToken = default)
    {
        var network = await FindAsync(id, cancellationToken).ConfigureAwait(false);
        var normalized = NetworkRules.Validate(name, cidr, await ExistingAsync(cancellationToken).ConfigureAwait(false), excludeId: id);

        network.Nome = name!.Trim();
        network.Cidr = normalized.ToString();
        network.Descrizione = Clean(description);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return network;
    }

    public async Task SetActiveAsync(int id, bool active, CancellationToken cancellationToken = default)
    {
        var network = await FindAsync(id, cancellationToken).ConfigureAwait(false);
        network.Attiva = active;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<Network> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Networks.FindAsync([id], cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Rete {id} non trovata.");

    private async Task<List<ExistingNetwork>> ExistingAsync(CancellationToken cancellationToken)
    {
        var networks = await db.Networks.AsNoTracking().Select(n => new { n.Id, n.Nome, n.Cidr })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return networks.ConvertAll(n => new ExistingNetwork(n.Id, n.Nome, Cidr.Parse(n.Cidr)));
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
