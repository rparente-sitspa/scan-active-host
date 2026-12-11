using System.Globalization;
using System.Net;
using IpMonitor.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Settings;

/// <summary>Intervallo ammesso e valore predefinito di un'impostazione numerica.</summary>
public sealed record SettingRange(string Key, int Min, int Max, int Default);

/// <summary>Legge e scrive le impostazioni nella tabella <c>settings</c>, con validazione degli intervalli ammessi.</summary>
public sealed class SettingsService(IpMonitorDbContext db)
{
    private sealed record IntRule(string Key, int Min, int Max, string Label, Func<ScanSettings, int> Get);

    private static readonly IntRule[] s_rules =
    [
        new(SettingKeys.IntervalMinutes, 5, 1440, "L'intervallo (minuti)", s => s.IntervalMinutes),
        new(SettingKeys.Parallelism, 1, 256, "Il parallelismo", s => s.Parallelism),
        new(SettingKeys.TimeoutMs, 100, 10_000, "Il timeout (ms)", s => s.TimeoutMs),
        new(SettingKeys.Attempts, 1, 5, "Il numero di tentativi", s => s.Attempts),
        new(SettingKeys.RetentionDays, 30, 3650, "La conservazione dei campioni (giorni)", s => s.RetentionDays),
        new(SettingKeys.MetricsWindowDays, 1, 365, "La finestra delle metriche (giorni)", s => s.MetricsWindowDays),
    ];

    public static IReadOnlyList<SettingRange> Ranges { get; } =
        [.. s_rules.Select(r => new SettingRange(r.Key, r.Min, r.Max, r.Get(new ScanSettings())))];

    /// <summary>Tutti gli errori, per chiave dell'impostazione, così la pagina li mostra accanto ai campi. Vuoto se è tutto valido.</summary>
    public static Dictionary<string, string> FieldErrors(ScanSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var errors = new Dictionary<string, string>();
        foreach (var rule in s_rules)
        {
            var value = rule.Get(settings);
            if (value < rule.Min || value > rule.Max)
            {
                errors[rule.Key] = string.Create(
                    CultureInfo.InvariantCulture, $"{rule.Label} deve essere tra {rule.Min} e {rule.Max}: {value} non è ammesso.");
            }
        }

        if (settings.DnsServer is { } dns && !IPAddress.TryParse(dns, out _))
        {
            errors[SettingKeys.DnsServer] = $"Il server DNS deve essere un indirizzo IP: {dns} non è valido.";
        }

        return errors;
    }

    /// <summary>
    /// Gli errori dei soli valori propri impostati in una rete, per chiave dell'impostazione: gli intervalli ammessi
    /// sono quelli dei predefiniti. Vuoto se è tutto valido.
    /// </summary>
    public static Dictionary<string, string> FieldErrors(NetworkParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var set = new HashSet<string>();
        void Mark(object? value, string key)
        {
            if (value is not null)
            {
                set.Add(key);
            }
        }

        Mark(parameters.IntervalMinutes, SettingKeys.IntervalMinutes);
        Mark(parameters.Parallelism, SettingKeys.Parallelism);
        Mark(parameters.TimeoutMs, SettingKeys.TimeoutMs);
        Mark(parameters.Attempts, SettingKeys.Attempts);
        Mark(parameters.DnsServer, SettingKeys.DnsServer);
        Mark(parameters.RetentionDays, SettingKeys.RetentionDays);
        Mark(parameters.MetricsWindowDays, SettingKeys.MetricsWindowDays);

        // Sopra i valori standard, che sono validi: gli errori possono venire solo dai valori della rete.
        return FieldErrors(parameters.ApplyTo(new ScanSettings()))
            .Where(e => set.Contains(e.Key))
            .ToDictionary(e => e.Key, e => e.Value);
    }

    /// <summary>I parametri effettivi di ogni rete, attiva o no: il valore proprio della rete, altrimenti il predefinito.</summary>
    public async Task<Dictionary<int, ScanSettings>> LoadForNetworksAsync(CancellationToken cancellationToken = default)
    {
        var defaults = await LoadAsync(cancellationToken).ConfigureAwait(false);
        var networks = await db.Networks.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        return networks.ToDictionary(n => n.Id, n => NetworkParameters.Of(n).ApplyTo(defaults));
    }

    /// <summary>
    /// L'intervallo più breve tra le reti attive, o il predefinito se non ce ne sono: la misura di "in ritardo" per lo
    /// storico e la home.
    /// </summary>
    public async Task<TimeSpan> ShortestActiveIntervalAsync(CancellationToken cancellationToken = default)
    {
        var defaults = await LoadAsync(cancellationToken).ConfigureAwait(false);
        var active = await db.Networks.AsNoTracking().Where(n => n.Attiva).ToListAsync(cancellationToken).ConfigureAwait(false);
        var minutes = active.Count == 0
            ? defaults.IntervalMinutes
            : active.Min(n => NetworkParameters.Of(n).ApplyTo(defaults).IntervalMinutes);
        return TimeSpan.FromMinutes(minutes);
    }

    public async Task<ScanSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        var stored = await db.Settings.AsNoTracking()
            .ToDictionaryAsync(s => s.Chiave, s => s.Valore, cancellationToken).ConfigureAwait(false);
        var defaults = new ScanSettings();

        // Un valore illeggibile o fuori intervallo (database modificato a mano) torna al predefinito.
        int Read(IntRule rule) =>
            stored.TryGetValue(rule.Key, out var text)
            && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            && value >= rule.Min && value <= rule.Max
                ? value
                : rule.Get(defaults);

        var dns = stored.GetValueOrDefault(SettingKeys.DnsServer);

        return new ScanSettings
        {
            IntervalMinutes = Read(s_rules[0]),
            Parallelism = Read(s_rules[1]),
            TimeoutMs = Read(s_rules[2]),
            Attempts = Read(s_rules[3]),
            RetentionDays = Read(s_rules[4]),
            MetricsWindowDays = Read(s_rules[5]),
            DnsServer = IPAddress.TryParse(dns, out _) ? dns : null,
        };
    }

    /// <summary>Valida tutti i valori e li salva insieme: se uno è fuori intervallo non viene salvato nulla.</summary>
    public async Task SaveAsync(ScanSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var values = Validate(settings);

        var existing = await db.Settings.ToDictionaryAsync(s => s.Chiave, cancellationToken).ConfigureAwait(false);
        foreach (var (key, value) in values)
        {
            if (existing.TryGetValue(key, out var row))
            {
                row.Valore = value;
            }
            else
            {
                db.Settings.Add(new Setting { Chiave = key, Valore = value });
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Al primo avvio scrive i valori predefiniti, senza toccare quelli già presenti.</summary>
    public async Task EnsureDefaultsAsync(CancellationToken cancellationToken = default)
    {
        var existing = await db.Settings.Select(s => s.Chiave).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var (key, value) in Validate(new ScanSettings()))
        {
            if (!existing.Contains(key))
            {
                db.Settings.Add(new Setting { Chiave = key, Valore = value });
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string, string> Validate(ScanSettings settings)
    {
        if (FieldErrors(settings).Values.FirstOrDefault() is { } error)
        {
            throw new SettingsValidationException(error);
        }

        var values = s_rules.ToDictionary(r => r.Key, r => r.Get(settings).ToString(CultureInfo.InvariantCulture));
        values[SettingKeys.DnsServer] = settings.DnsServer ?? string.Empty;
        return values;
    }
}
