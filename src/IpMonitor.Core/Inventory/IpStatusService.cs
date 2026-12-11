using System.Globalization;
using IpMonitor.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Inventory;

/// <summary>Lo stato manuale di un IP con chi l'ha modificato e quando (UTC).</summary>
public sealed record IpStatusInfo(IpState? Stato, string? Nota, string? ModificatoDa, DateTime? ModificatoIl)
{
    /// <summary>Il nome impostato a mano; null se l'IP usa il nome DNS.</summary>
    public string? Nome { get; init; }

    /// <summary>Un IP mai valutato: nessuno stato e nessuna nota.</summary>
    public static readonly IpStatusInfo None = new(null, null, null, null);
}

public enum IpStatusSaveResult
{
    Salvato,

    /// <summary>Stato, nome e nota erano già quelli: autore e data non cambiano.</summary>
    NessunaModifica,
}

public sealed class IpStatusValidationException : Exception
{
    public IpStatusValidationException()
    {
    }

    public IpStatusValidationException(string message)
        : base(message)
    {
    }

    public IpStatusValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Stato manuale degli IP (spec stato-ip).</summary>
public sealed class IpStatusService(IpMonitorDbContext db, TimeProvider time)
{
    public const int MaxNoteLength = 1000;

    public const int MaxNameLength = 255;

    private static readonly CultureInfo s_italian = CultureInfo.GetCultureInfo("it-IT");

    public async Task<IpStatusInfo> GetAsync(int ipId, CancellationToken cancellationToken = default)
    {
        var status = await db.IpStatuses.AsNoTracking()
            .FirstOrDefaultAsync(s => s.IpId == ipId, cancellationToken).ConfigureAwait(false);
        return status is null
            ? IpStatusInfo.None
            : new IpStatusInfo(status.Stato, status.Nota, status.ModificatoDa, status.ModificatoIl) { Nome = status.Nome };
    }

    /// <summary>Salva stato e nota, lasciando com'è il nome impostato.</summary>
    public Task<IpStatusSaveResult> SaveAsync(int ipId, IpState? state, string? note, string user, CancellationToken cancellationToken = default) =>
        SaveCoreAsync(ipId, state, keepName: true, name: null, note, user, cancellationToken);

    /// <summary>
    /// Salva stato, nome impostato e nota. Registra autore e data solo se qualcosa cambia davvero:
    /// spazi in fondo e a capo CRLF del browser non contano come modifiche. Un nome vuoto torna al nome DNS.
    /// </summary>
    public Task<IpStatusSaveResult> SaveAsync(int ipId, IpState? state, string? name, string? note, string user, CancellationToken cancellationToken = default) =>
        SaveCoreAsync(ipId, state, keepName: false, name, note, user, cancellationToken);

    private async Task<IpStatusSaveResult> SaveCoreAsync(
        int ipId, IpState? state, bool keepName, string? name, string? note, string user, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(user);

        var cleanName = name?.Trim() is { Length: > 0 } trimmed ? trimmed : null;
        if (cleanName?.Length > MaxNameLength)
        {
            throw new IpStatusValidationException(string.Create(
                s_italian,
                $"Il nome può avere al massimo {MaxNameLength:N0} caratteri: ne ha {cleanName.Length:N0}."));
        }

        var cleanNote = CleanNote(note);
        if (cleanNote?.Length > MaxNoteLength)
        {
            throw new IpStatusValidationException(string.Create(
                s_italian,
                $"La nota può avere al massimo {MaxNoteLength:N0} caratteri: ne ha {cleanNote.Length:N0}."));
        }

        if (!await db.IpAddresses.AnyAsync(i => i.Id == ipId, cancellationToken).ConfigureAwait(false))
        {
            throw new KeyNotFoundException($"IP {ipId} non trovato.");
        }

        var status = await db.IpStatuses.FirstOrDefaultAsync(s => s.IpId == ipId, cancellationToken).ConfigureAwait(false);
        if (keepName)
        {
            cleanName = status?.Nome;
        }

        if (status is null)
        {
            if (state is null && cleanNote is null && cleanName is null)
            {
                return IpStatusSaveResult.NessunaModifica;
            }

            status = new IpStatus { IpId = ipId, ModificatoDa = user };
            db.IpStatuses.Add(status);
        }
        else if (status.Stato == state && status.Nota == cleanNote && status.Nome == cleanName)
        {
            return IpStatusSaveResult.NessunaModifica;
        }

        status.Stato = state;
        status.Nome = cleanName;
        status.Nota = cleanNote;
        status.ModificatoDa = user;
        status.ModificatoIl = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return IpStatusSaveResult.Salvato;
    }

    private static string? CleanNote(string? note)
    {
        var clean = note?.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        return string.IsNullOrEmpty(clean) ? null : clean;
    }
}
