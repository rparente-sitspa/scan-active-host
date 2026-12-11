using System.Globalization;

namespace IpMonitor.Core.Web;

/// <summary>
/// Orari mostrati nelle pagine: dal formato UTC del database al fuso del server,
/// nel formato italiano (spec riepilogo-reti, orari nel fuso del server).
/// </summary>
public sealed class ServerTime(TimeZoneInfo serverTimeZone, TimeProvider time)
{
    private static readonly CultureInfo s_italian = CultureInfo.GetCultureInfo("it-IT");

    public DateTime NowUtc => time.GetUtcNow().UtcDateTime;

    public DateOnly Today => DateOnly.FromDateTime(ToLocal(NowUtc));

    public DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), serverTimeZone);

    public string Format(DateTime? utc) => utc is { } value ? ToLocal(value).ToString("dd/MM/yyyy HH:mm", s_italian) : string.Empty;

    public string FormatDate(DateTime? utc) => utc is { } value ? ToLocal(value).ToString("dd/MM/yyyy", s_italian) : string.Empty;

    public string FormatTime(DateTime? utc) => utc is { } value ? ToLocal(value).ToString("HH:mm", s_italian) : string.Empty;

    public static string FormatDay(DateOnly day) => day.ToString("dd/MM/yyyy", s_italian);
}
