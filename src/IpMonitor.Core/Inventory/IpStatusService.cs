using System.Globalization;
using IpMonitor.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Inventory;

/// <summary>Lo stato manuale di un IP con chi l'ha modificato e quando (UTC).</summary>
public sealed record IpStatusInfo(IpState? Stato, string? Nota, string? ModificatoDa, DateTime? ModificatoIl)
{
    /// <summary>Un IP mai valutato: nessuno stato e nessuna nota.</summary>
    public static readonly IpStatusInfo None = new(null, null, null, null);
}

public enum IpStatusSaveResult
{
    Salvato,

    /// <summary>Stato e nota erano già quelli: autore e data non cambiano.</summary>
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

    private static readonly CultureInfo s_italian = CultureInfo.GetCultureInfo("it-IT");

    public async Task<IpStatusInfo> GetAsync(int ipId, CancellationToken cancellationToken = default)
    {
        var status = await db.IpStatuses.AsNoTracking()
            .FirstOrDefaultAsync(s => s.IpId == ipId, cancellationToken).ConfigureAwait(false);
        return status is null ? IpStatusInfo.None : new IpStatusInfo(status.Stato, status.Nota, status.ModificatoDa, status.ModificatoIl);
    }

    /// <summary>
    /// Salva stato e nota. Registra autore e data solo se qualcosa cambia davvero:
    /// spazi in fondo e a capo CRLF del browser non contano come modifiche.
    /// </summary>
    public async Task<IpStatusSaveResult> SaveAsync(int ipId, IpState? state, string? note, string user, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(user);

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
        if (status is null)
        {
            if (state is null && cleanNote is null)
            {
                return IpStatusSaveResult.NessunaModifica;
            }

            status = new IpStatus { IpId = ipId, ModificatoDa = user };
            db.IpStatuses.Add(status);
        }
        else if (status.Stato == state && status.Nota == cleanNote)
        {
            return IpStatusSaveResult.NessunaModifica;
        }

        status.Stato = state;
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
