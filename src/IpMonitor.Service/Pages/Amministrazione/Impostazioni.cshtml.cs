using System.Globalization;
using IpMonitor.Core.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Amministrazione;

/// <summary>Un campo numerico del modulo: nome nel modulo, chiave dell'impostazione ed etichetta.</summary>
public sealed record SettingField(string Nome, string Chiave, string Etichetta, SettingRange Intervallo);

/// <summary>Impostazioni di scansione (spec amministrazione). Solo amministratori: vedi la cartella.</summary>
public sealed class ImpostazioniModel(SettingsService settings) : PageModel
{
    public const string DnsField = nameof(ScanSettings.DnsServer);

    public static IReadOnlyList<SettingField> Campi { get; } =
    [
        Campo(nameof(ScanSettings.IntervalMinutes), SettingKeys.IntervalMinutes, "Intervallo di scansione (minuti)"),
        Campo(nameof(ScanSettings.Parallelism), SettingKeys.Parallelism, "Ping contemporanei"),
        Campo(nameof(ScanSettings.TimeoutMs), SettingKeys.TimeoutMs, "Timeout del ping (millisecondi)"),
        Campo(nameof(ScanSettings.Attempts), SettingKeys.Attempts, "Tentativi per IP"),
        Campo(nameof(ScanSettings.RetentionDays), SettingKeys.RetentionDays, "Conservazione dei risultati dei singoli cicli (giorni)"),
        Campo(nameof(ScanSettings.MetricsWindowDays), SettingKeys.MetricsWindowDays, "Finestra di presenza e tasso di risposta (giorni)"),
    ];

    /// <summary>I valori mostrati nel modulo, per nome del campo: quelli salvati o quelli appena inviati.</summary>
    public Dictionary<string, string> Valori { get; } = [];

    /// <summary>Errori accanto ai campi, per nome del campo.</summary>
    public Dictionary<string, string> Errori { get; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var current = await settings.LoadAsync(cancellationToken);
        Valori[nameof(ScanSettings.IntervalMinutes)] = Text(current.IntervalMinutes);
        Valori[nameof(ScanSettings.Parallelism)] = Text(current.Parallelism);
        Valori[nameof(ScanSettings.TimeoutMs)] = Text(current.TimeoutMs);
        Valori[nameof(ScanSettings.Attempts)] = Text(current.Attempts);
        Valori[nameof(ScanSettings.RetentionDays)] = Text(current.RetentionDays);
        Valori[nameof(ScanSettings.MetricsWindowDays)] = Text(current.MetricsWindowDays);
        Valori[DnsField] = current.DnsServer ?? string.Empty;
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        int Number(string field)
        {
            var text = Request.Form[field].ToString().Trim();
            Valori[field] = text;
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }

            Errori[field] = "Scrivi un numero intero.";
            return Campi.Single(c => c.Nome == field).Intervallo.Default;
        }

        var dns = Request.Form[DnsField].ToString().Trim();
        Valori[DnsField] = dns;

        var nuove = new ScanSettings
        {
            IntervalMinutes = Number(nameof(ScanSettings.IntervalMinutes)),
            Parallelism = Number(nameof(ScanSettings.Parallelism)),
            TimeoutMs = Number(nameof(ScanSettings.TimeoutMs)),
            Attempts = Number(nameof(ScanSettings.Attempts)),
            RetentionDays = Number(nameof(ScanSettings.RetentionDays)),
            MetricsWindowDays = Number(nameof(ScanSettings.MetricsWindowDays)),
            DnsServer = dns.Length == 0 ? null : dns,
        };

        foreach (var (chiave, messaggio) in SettingsService.FieldErrors(nuove))
        {
            var field = chiave == SettingKeys.DnsServer ? DnsField : Campi.Single(c => c.Chiave == chiave).Nome;
            Errori.TryAdd(field, messaggio);
        }

        // Anche un solo errore e non si salva niente (spec amministrazione, errori nelle impostazioni).
        if (Errori.Count > 0)
        {
            return Page();
        }

        await settings.SaveAsync(nuove, cancellationToken);
        TempData["Messaggio"] = "Impostazioni salvate. Valgono dal prossimo ciclo di scansione.";
        return RedirectToPage();
    }

    private static SettingField Campo(string nome, string chiave, string etichetta) =>
        new(nome, chiave, etichetta, SettingsService.Ranges.Single(r => r.Key == chiave));

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}
