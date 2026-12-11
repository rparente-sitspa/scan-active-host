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
/// Esegue i cicli uno alla volta (spec scansione): il primo poco dopo l'avvio, poi uno ogni intervallo
/// dall'inizio del precedente. Accetta richieste di scansione immediata senza spostare la pianificazione.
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
            DateTime? lastPlannedStart = null;
            var lastCycleEnd = DateTime.MinValue;
            var nextStart = Now + StartupDelay;

            while (!stoppingToken.IsCancellationRequested)
            {
                if (Now < nextStart)
                {
                    var wait = nextStart - Now < SettingsRefresh ? nextStart - Now : SettingsRefresh;
                    if (await WaitAsync(wait, stoppingToken).ConfigureAwait(false) is { } request)
                    {
                        LogManualCycle();
                        await RunCycleAsync(request.NetworkIds, stoppingToken).ConfigureAwait(false);
                        lastCycleEnd = Now;
                    }

                    // Rilegge l'intervallo: una modifica vale dal ciclo successivo, senza riavvio.
                    // Le scadenze cadute mentre un ciclo era in corso restano saltate.
                    if (lastPlannedStart is { } last)
                    {
                        var interval = await runner.GetIntervalAsync(stoppingToken).ConfigureAwait(false);
                        nextStart = ScanPlanner.AfterCycle(last, interval, lastCycleEnd);
                    }

                    continue;
                }

                var start = Now;
                _requests.Reader.TryRead(out _); // una richiesta arrivata adesso è soddisfatta da questo ciclo, che scansiona tutto
                await RunCycleAsync(null, stoppingToken).ConfigureAwait(false);
                lastPlannedStart = start;
                lastCycleEnd = Now;
                nextStart = ScanPlanner.AfterCycle(start, await runner.GetIntervalAsync(stoppingToken).ConfigureAwait(false), lastCycleEnd);
                LogNextCycle(nextStart);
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Prossimo ciclo pianificato alle {NextStart:u}")]
    private partial void LogNextCycle(DateTime nextStart);

    [LoggerMessage(Level = LogLevel.Error, Message = "Il ciclo di scansione non è potuto partire")]
    private partial void LogCycleCrashed(Exception exception);
}
