using System.Globalization;
using IpMonitor.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Inventory;

/// <summary>La scelta delle reti della home non rispetta le regole: non è stato salvato nulla.</summary>
public sealed class HomeNetworksValidationException : Exception
{
    public HomeNetworksValidationException()
    {
    }

    public HomeNetworksValidationException(string message)
        : base(message)
    {
    }

    public HomeNetworksValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Le reti della home di ogni utente (spec home, design D16). Senza righe valgono le prime
/// <see cref="MaxNetworks"/> reti attive in ordine di nome; salvare una scelta vuota torna a quelle.
/// </summary>
public sealed class HomeNetworksService(IpMonitorDbContext db)
{
    public const int MaxNetworks = 9;

    public Task<bool> HasChoiceAsync(int userId, CancellationToken cancellationToken = default) =>
        db.UserHomeNetworks.AnyAsync(h => h.UserId == userId, cancellationToken);

    /// <summary>Le reti da mostrare nella home dell'utente, in ordine di nome.</summary>
    public async Task<IReadOnlyList<int>> HomeNetworkIdsAsync(int userId, CancellationToken cancellationToken = default)
    {
        var scelte = db.UserHomeNetworks.Where(h => h.UserId == userId).Select(h => h.NetworkId);
        if (await scelte.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return await db.Networks.Where(n => scelte.Contains(n.Id))
                .OrderBy(n => n.Nome).Select(n => n.Id)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
        }

        return await db.Networks.Where(n => n.Attiva)
            .OrderBy(n => n.Nome).Select(n => n.Id).Take(MaxNetworks)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Sostituisce la scelta dell'utente. Reti ripetute o inesistenti sono ignorate.</summary>
    public async Task SaveAsync(int userId, IEnumerable<int> networkIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(networkIds);
        var richieste = networkIds.Distinct().ToList();
        var esistenti = await db.Networks.Where(n => richieste.Contains(n.Id)).Select(n => n.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        if (esistenti.Count > MaxNetworks)
        {
            throw new HomeNetworksValidationException(string.Create(
                CultureInfo.InvariantCulture, $"Puoi scegliere al massimo {MaxNetworks} reti: ne hai scelte {esistenti.Count}."));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await db.UserHomeNetworks.Where(h => h.UserId == userId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        db.UserHomeNetworks.AddRange(esistenti.Select(id => new UserHomeNetwork { UserId = userId, NetworkId = id }));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }
}
