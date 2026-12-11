using System.Globalization;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IpMonitor.Service.Pages.Amministrazione.Reti;

/// <summary>
/// I campi di una rete, comuni a Nuova rete e Modifica (spec amministrazione): nome, CIDR, descrizione e i parametri
/// propri, che restano vuoti per usare il predefinito.
/// </summary>
public abstract class NetworkFormModel(SettingsService settings) : PageModel
{
    [BindProperty]
    public string? Nome { get; set; }

    [BindProperty]
    public string? Cidr { get; set; }

    [BindProperty]
    public string? Descrizione { get; set; }

    /// <summary>I parametri come testo, per nome del campo: quelli salvati o quelli appena inviati.</summary>
    public Dictionary<string, string> Parametri { get; } = [];

    /// <summary>I valori predefiniti, mostrati accanto a ogni parametro.</summary>
    public ScanSettings Predefiniti { get; private set; } = new();

    /// <summary>Errori accanto ai campi, per nome del campo; "" per un errore generale.</summary>
    public Dictionary<string, string> Errori { get; } = [];

    public abstract string Salva { get; }

    /// <summary>Il valore predefinito di un parametro numerico, per nome del campo.</summary>
    public string DefaultOf(string field) => (field switch
    {
        nameof(ScanSettings.IntervalMinutes) => Predefiniti.IntervalMinutes,
        nameof(ScanSettings.Parallelism) => Predefiniti.Parallelism,
        nameof(ScanSettings.TimeoutMs) => Predefiniti.TimeoutMs,
        nameof(ScanSettings.Attempts) => Predefiniti.Attempts,
        nameof(ScanSettings.RetentionDays) => Predefiniti.RetentionDays,
        nameof(ScanSettings.MetricsWindowDays) => Predefiniti.MetricsWindowDays,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    }).ToString(CultureInfo.InvariantCulture);

    protected async Task LoadDefaultsAsync(CancellationToken cancellationToken) =>
        Predefiniti = await settings.LoadAsync(cancellationToken);

    protected void ShowParameters(NetworkParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        Parametri[nameof(ScanSettings.IntervalMinutes)] = Text(parameters.IntervalMinutes);
        Parametri[nameof(ScanSettings.Parallelism)] = Text(parameters.Parallelism);
        Parametri[nameof(ScanSettings.TimeoutMs)] = Text(parameters.TimeoutMs);
        Parametri[nameof(ScanSettings.Attempts)] = Text(parameters.Attempts);
        Parametri[nameof(ScanSettings.RetentionDays)] = Text(parameters.RetentionDays);
        Parametri[nameof(ScanSettings.MetricsWindowDays)] = Text(parameters.MetricsWindowDays);
        Parametri[ImpostazioniModel.DnsField] = parameters.DnsServer ?? string.Empty;
    }

    /// <summary>I parametri inviati; null, con gli errori accanto ai campi, se uno non è valido.</summary>
    protected NetworkParameters? ReadParameters()
    {
        int? Number(string field)
        {
            var text = Request.Form[field].ToString().Trim();
            Parametri[field] = text;
            if (text.Length == 0)
            {
                return null;
            }

            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }

            Errori[field] = "Scrivi un numero intero.";
            return null;
        }

        var dns = Request.Form[ImpostazioniModel.DnsField].ToString().Trim();
        Parametri[ImpostazioniModel.DnsField] = dns;

        var parameters = new NetworkParameters
        {
            IntervalMinutes = Number(nameof(ScanSettings.IntervalMinutes)),
            Parallelism = Number(nameof(ScanSettings.Parallelism)),
            TimeoutMs = Number(nameof(ScanSettings.TimeoutMs)),
            Attempts = Number(nameof(ScanSettings.Attempts)),
            RetentionDays = Number(nameof(ScanSettings.RetentionDays)),
            MetricsWindowDays = Number(nameof(ScanSettings.MetricsWindowDays)),
            DnsServer = dns.Length == 0 ? null : dns,
        };

        foreach (var (key, message) in SettingsService.FieldErrors(parameters))
        {
            Errori.TryAdd(FieldOf(key), message);
        }

        return Errori.Count == 0 ? parameters : null;
    }

    protected void ShowError(NetworkValidationException ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        if (ex.ParameterErrors.Count > 0)
        {
            foreach (var (key, message) in ex.ParameterErrors)
            {
                Errori.TryAdd(FieldOf(key), message);
            }
        }
        else
        {
            Errori[ex.Field?.ToString() ?? string.Empty] = ex.Message;
        }
    }

    private static string FieldOf(string settingKey) =>
        settingKey == SettingKeys.DnsServer ? ImpostazioniModel.DnsField : ImpostazioniModel.Campi.Single(c => c.Chiave == settingKey).Nome;

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
}
