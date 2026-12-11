using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IpMonitor.Core.Scanning;

public enum ScanRequestResult
{
    Accepted,
    AlreadyRunning,
}

/// <summary>Quello che l'interfaccia web può chiedere allo scheduler.</summary>
public interface IScanControl
{
    bool IsRunning { get; }

    /// <summary>Chiede un ciclo subito, sulle reti indicate oppure, con null, su tutte le reti attive.</summary>
    ScanRequestResult RequestImmediateScan(IReadOnlyCollection<int>? networkIds);

    /// <summary>
    /// Esegue un'operazione mentre nessun ciclo è in corso, impedendo che ne parta uno a metà.
    /// Restituisce false, senza eseguirla, se un ciclo è in corso.
    /// </summary>
    Task<bool> TryRunExclusiveAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);
}

/// <summary>
/// Esegue i cicli uno alla volta (spec scansione): il primo poco dopo l'avvio su tutte le reti attive, poi ogni rete
/// a un suo intervallo dall'inizio della sua ultima scansione pianificata; un ciclo prende tutte le reti in scadenza.
/// Accetta richieste di scansione immediata senza spostare le scadenze.
/// </summary>
public sealed partial class ScanScheduler(IScanRunner runner, TimeProvider time, ILogger<ScanScheduler> logger) : BackgroundService, IScanControl
{
    public static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(10);

    /// <summary>Ogni quanto, durante l'attesa, si rilegge l'intervallo: una modifica vale senza riavvio.</summary>
    public static readonly TimeSpan SettingsRefresh = TimeSpan.FromMinutes(1);

    private readonly Channel<ScanRequest> _requests = Channel.CreateBounded<ScanRequest>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    /// <summary>Tenuto per tutto un ciclo e per le operazioni esclusive, come l'eliminazione di un ciclo.</summary>
    private readonly SemaphoreSlim _cycleLock = new(1, 1);

    private volatile bool _running;

    /// <summary>Per i test: lo scheduler sta per mettersi in attesa del prossimo ciclo.</summary>
    internal event Action? Waiting;

    public bool IsRunning => _running;

    /// <summary>Avvia subito un ciclo, se non ce n'è già uno in corso.</summary>
    public ScanRequestResult RequestImmediateScan(IReadOnlyCollection<int>? networkIds)
    {
        if (_running)
        {
            return ScanRequestResult.AlreadyRunning;
        }

        _requests.Writer.TryWrite(new ScanRequest(networkIds?.ToArray()));
        return ScanRequestResult.Accepted;
    }

    public async Task<bool> TryRunExclusiveAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (!await _cycleLock.WaitAsync(TimeSpan.Zero, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        try
        {
            await action(cancellationToken).ConfigureAwait(false);
            return true;
        }
        finally
        {
            _cycleLock.Release();
        }
    }

    public override void Dispose()
    {
        _cycleLock.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await runner.MarkInterruptedAsync(stoppingToken).ConfigureAwait(false);

            // Inizio dell'ultima scansione pianificata di ogni rete (design D20). Una rete che non c'è è in scadenza subito.
            var lastPlanned = new Dictionary<int, DateTime>();
            var lastCycleEnd = DateTime.MinValue;
            var firstStart = Now + StartupDelay;

            while (!stoppingToken.IsCancellationRequested)
            {
                // Riletti a ogni giro: una modifica degli intervalli o una rete nuova valgono senza riavvio.
                var intervals = await runner.GetIntervalsAsync(stoppingToken).ConfigureAwait(false);
                DateTime NextStart(int network) =>
                    lastPlanned.TryGetValue(network, out var last)
                        ? ScanPlanner.AfterCycle(last, intervals[network], lastCycleEnd)
                        : firstStart;

                var now = Now;
                var due = intervals.Keys.Where(n => NextStart(n) <= now).Order().ToList();
                if (due.Count > 0)
                {
                    await RunCycleAsync(due, stoppingToken).ConfigureAwait(false);
                    foreach (var network in due)
                    {
                        lastPlanned[network] = now;
                    }

                    lastCycleEnd = Now;
                    var nextPlanned = intervals.Keys.Select(NextStart).Min();
                    LogNextCycle(nextPlanned);

                    continue;
                }

                var next = intervals.Count == 0 ? now + SettingsRefresh : intervals.Keys.Select(NextStart).Min();
                var wait = next - now < SettingsRefresh ? next - now : SettingsRefresh;
                if (await WaitAsync(wait, stoppingToken).ConfigureAwait(false) is { } request)
                {
                    LogManualCycle();
                    await RunCycleAsync(request.NetworkIds, stoppingToken).ConfigureAwait(false);
                    lastCycleEnd = Now; // le scadenze cadute durante il ciclo restano saltate
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Arresto del servizio: un eventuale ciclo in corso resta aperto e al riavvio diventa "interrotto".
        }
    }

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    private async Task RunCycleAsync(IReadOnlyCollection<int>? networkIds, CancellationToken stoppingToken)
    {
        await _cycleLock.WaitAsync(stoppingToken).ConfigureAwait(false);
        _running = true;
        try
        {
            await runner.RunCycleAsync(networkIds, stoppingToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Il ciclo registra già i propri errori; qui arrivano solo quelli che gli hanno impedito di partire.
            LogCycleCrashed(ex);
        }
        finally
        {
            _running = false;
            _cycleLock.Release();
        }
    }

    /// <summary>Attende la scadenza oppure una richiesta di scansione immediata; restituisce la richiesta, se è arrivata.</summary>
    private async Task<ScanRequest?> WaitAsync(TimeSpan wait, CancellationToken stoppingToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var delay = Task.Delay(wait, time, cts.Token);
        var request = _requests.Reader.WaitToReadAsync(cts.Token).AsTask();
        Waiting?.Invoke(); // dopo aver creato il timer: un avanzamento dell'orologio non può andare perso
        await Task.WhenAny(delay, request).ConfigureAwait(false);
        await cts.CancelAsync().ConfigureAwait(false);
        stoppingToken.ThrowIfCancellationRequested();
        return _requests.Reader.TryRead(out var received) ? received : null;
    }

    /// <summary>Una richiesta di scansione immediata: NetworkIds null vuol dire tutte le reti attive.</summary>
    private sealed record ScanRequest(IReadOnlyCollection<int>? NetworkIds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Scansione immediata richiesta")]
    private partial void LogManualCycle();

    [LoggerMessage(Level = LogLevel.Information, Message = "Prossima scansione pianificata alle {NextStart:u}")]
    private partial void LogNextCycle(DateTime nextStart);

    [LoggerMessage(Level = LogLevel.Error, Message = "Il ciclo di scansione non è potuto partire")]
    private partial void LogCycleCrashed(Exception exception);
}
