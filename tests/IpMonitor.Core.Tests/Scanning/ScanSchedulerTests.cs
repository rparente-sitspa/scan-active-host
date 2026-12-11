using IpMonitor.Core.Scanning;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace IpMonitor.Core.Tests.Scanning;

public sealed class ScanSchedulerTests : IAsyncLifetime
{
    private static readonly DateTimeOffset s_avvio = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan s_attesa = TimeSpan.FromSeconds(5);

    private readonly FakeTimeProvider _time = new(s_avvio);
    private readonly FakeRunner _runner;
    private readonly ScanScheduler _scheduler;
    private readonly SemaphoreSlim _inAttesa = new(0);

    public ScanSchedulerTests()
    {
        _runner = new FakeRunner(_time);
        _scheduler = new ScanScheduler(_runner, _time, NullLogger<ScanScheduler>.Instance);
        _scheduler.Waiting += () => _inAttesa.Release();
    }

    public async ValueTask InitializeAsync()
    {
        await _scheduler.StartAsync(TestContext.Current.CancellationToken);
        await AttendiCheAspettiAsync();
    }

    public async ValueTask DisposeAsync()
    {
        _runner.Sblocca();
        await _scheduler.StopAsync(CancellationToken.None);
        _scheduler.Dispose();
        _inAttesa.Dispose();
    }

    private async Task AttendiCheAspettiAsync()
    {
        Assert.True(await _inAttesa.WaitAsync(s_attesa, TestContext.Current.CancellationToken), "Lo scheduler non è tornato in attesa");
    }

    /// <summary>Avanza l'orologio un minuto alla volta, aspettando ogni volta che lo scheduler torni in attesa.</summary>
    private async Task AvanzaAsync(TimeSpan durata)
    {
        for (var passo = TimeSpan.Zero; passo < durata; passo += TimeSpan.FromMinutes(1))
        {
            _time.Advance(TimeSpan.FromMinutes(1));
            await AttendiCheAspettiAsync();
        }
    }

    [Fact]
    public async Task Al_riavvio_segna_come_interrotti_i_cicli_rimasti_aperti()
    {
        Assert.Equal(1, _runner.Interrotti);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Il_primo_ciclo_parte_entro_un_minuto_dall_avvio()
    {
        await AvanzaAsync(TimeSpan.FromMinutes(1));

        var inizio = Assert.Single(_runner.Inizi);
        Assert.InRange(inizio - s_avvio, TimeSpan.Zero, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Con_l_intervallo_predefinito_i_cicli_partono_ogni_ora()
    {
        await AvanzaAsync(TimeSpan.FromMinutes(121));

        Assert.Equal(3, _runner.Inizi.Count);
        Assert.Equal(TimeSpan.FromHours(1), _runner.Inizi[1] - _runner.Inizi[0]);
        Assert.Equal(TimeSpan.FromHours(1), _runner.Inizi[2] - _runner.Inizi[1]);
    }

    [Fact]
    public async Task Un_intervallo_modificato_vale_dal_ciclo_successivo_senza_riavvio()
    {
        await AvanzaAsync(TimeSpan.FromMinutes(1));
        _runner.Intervallo = TimeSpan.FromMinutes(30);

        await AvanzaAsync(TimeSpan.FromMinutes(31));

        Assert.Equal(2, _runner.Inizi.Count);
        Assert.Equal(TimeSpan.FromMinutes(30), _runner.Inizi[1] - _runner.Inizi[0]);
    }

    [Fact]
    public async Task Un_ciclo_lungo_non_ne_fa_partire_un_secondo_in_parallelo()
    {
        _runner.Blocca();
        _time.Advance(TimeSpan.FromMinutes(1));
        await _runner.AttendiInizioAsync();

        _time.Advance(TimeSpan.FromMinutes(70)); // scade l'intervallo mentre il ciclo è ancora in corso
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Single(_runner.Inizi);
        Assert.Equal(ScanRequestResult.AlreadyRunning, _scheduler.RequestImmediateScan(null));

        _runner.Sblocca();
        await AttendiCheAspettiAsync();
        Assert.Single(_runner.Inizi);
        Assert.Equal(1, _runner.MassimoContemporanei);

        // Il ciclo delle 10:00 è saltato: il prossimo è alle 11:00 (inizio + 2 intervalli)
        await AvanzaAsync(TimeSpan.FromMinutes(50));
        Assert.Equal(2, _runner.Inizi.Count);
        Assert.Equal(TimeSpan.FromHours(2), _runner.Inizi[1] - _runner.Inizi[0]);
    }

    [Fact]
    public async Task La_scansione_immediata_parte_subito_e_non_sposta_la_pianificazione()
    {
        await AvanzaAsync(TimeSpan.FromMinutes(1));
        await AvanzaAsync(TimeSpan.FromMinutes(20));

        Assert.Equal(ScanRequestResult.Accepted, _scheduler.RequestImmediateScan(null));
        await AttendiCheAspettiAsync();

        Assert.Equal(2, _runner.Inizi.Count);
        Assert.Equal(TimeSpan.FromMinutes(20), _runner.Inizi[1] - _runner.Inizi[0]);

        await AvanzaAsync(TimeSpan.FromMinutes(40));
        Assert.Equal(3, _runner.Inizi.Count);
        Assert.Equal(TimeSpan.FromHours(1), _runner.Inizi[2] - _runner.Inizi[0]);
    }

    [Fact]
    public async Task La_scansione_immediata_passa_le_reti_scelte_e_il_ciclo_pianificato_quelle_in_scadenza()
    {
        await AvanzaAsync(TimeSpan.FromMinutes(1));

        Assert.Equal(ScanRequestResult.Accepted, _scheduler.RequestImmediateScan([7]));
        await AttendiCheAspettiAsync();
        await AvanzaAsync(TimeSpan.FromMinutes(60));

        Assert.Equal(3, _runner.Reti.Count);
        Assert.Equal([1], Assert.IsType<int[]>(_runner.Reti[0]));
        Assert.Equal([7], Assert.IsType<int[]>(_runner.Reti[1]));
        Assert.Equal([1], Assert.IsType<int[]>(_runner.Reti[2]));
    }

    [Fact]
    public async Task La_scansione_immediata_senza_reti_scansiona_tutte_le_reti_attive()
    {
        Assert.Equal(ScanRequestResult.Accepted, _scheduler.RequestImmediateScan(null));
        await AttendiCheAspettiAsync();

        Assert.Null(Assert.Single(_runner.Reti));
    }

    [Fact]
    public async Task Un_operazione_esclusiva_parte_solo_senza_un_ciclo_in_corso()
    {
        var eseguite = 0;
        Assert.True(await _scheduler.TryRunExclusiveAsync(_ => { eseguite++; return Task.CompletedTask; }, TestContext.Current.CancellationToken));
        Assert.Equal(1, eseguite);

        _runner.Blocca();
        _time.Advance(TimeSpan.FromMinutes(1));
        await _runner.AttendiInizioAsync();

        Assert.False(await _scheduler.TryRunExclusiveAsync(_ => { eseguite++; return Task.CompletedTask; }, TestContext.Current.CancellationToken));
        Assert.Equal(1, eseguite);
    }

    [Fact]
    public async Task Un_ciclo_aspetta_che_finisca_l_operazione_esclusiva()
    {
        var sblocca = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var iniziata = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var operazione = _scheduler.TryRunExclusiveAsync(
            async ct =>
            {
                iniziata.SetResult();
                await sblocca.Task.WaitAsync(ct);
            },
            TestContext.Current.CancellationToken);
        await iniziata.Task.WaitAsync(s_attesa, TestContext.Current.CancellationToken);

        Assert.Equal(ScanRequestResult.Accepted, _scheduler.RequestImmediateScan(null));
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Empty(_runner.Inizi);

        sblocca.SetResult();
        Assert.True(await operazione);
        await AttendiCheAspettiAsync();
        Assert.Single(_runner.Inizi);
    }

    // --- Pianificazione per rete (spec scansione, design D20)

    [Fact]
    public async Task Il_primo_ciclo_scansiona_tutte_le_reti_attive()
    {
        _runner.Intervalli = new() { [1] = TimeSpan.FromMinutes(60), [2] = TimeSpan.FromMinutes(15) };

        await AvanzaAsync(TimeSpan.FromMinutes(1));

        Assert.Equal([1, 2], Assert.IsType<int[]>(Assert.Single(_runner.Reti)));
    }

    [Fact]
    public async Task Ogni_rete_ha_il_suo_intervallo()
    {
        _runner.Intervalli = new() { [1] = TimeSpan.FromMinutes(60), [2] = TimeSpan.FromMinutes(15) };

        await AvanzaAsync(TimeSpan.FromMinutes(61));

        Assert.Equal(5, _runner.Inizi.Count);
        Assert.Equal([[1, 2], [2], [2], [2], [1, 2]], _runner.Reti.Select(r => Assert.IsType<int[]>(r)));
        Assert.Equal(
            [TimeSpan.Zero, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(30), TimeSpan.FromMinutes(45), TimeSpan.FromMinutes(60)],
            _runner.Inizi.Select(i => i - _runner.Inizi[0]));
    }

    [Fact]
    public async Task Una_rete_nuova_viene_scansionata_entro_un_minuto()
    {
        await AvanzaAsync(TimeSpan.FromMinutes(5));
        _runner.Intervalli = new() { [1] = TimeSpan.FromMinutes(60), [3] = TimeSpan.FromMinutes(60) };

        await AvanzaAsync(TimeSpan.FromMinutes(1));

        Assert.Equal(2, _runner.Inizi.Count);
        Assert.Equal([3], Assert.IsType<int[]>(_runner.Reti[1]));
    }

    [Fact]
    public async Task Senza_reti_attive_non_parte_nessun_ciclo()
    {
        _runner.Intervalli = [];

        await AvanzaAsync(TimeSpan.FromMinutes(5));

        Assert.Empty(_runner.Inizi);
    }

    [Fact]
    public async Task La_scansione_immediata_non_sposta_le_scadenze_delle_reti()
    {
        _runner.Intervalli = new() { [1] = TimeSpan.FromMinutes(60), [2] = TimeSpan.FromMinutes(60) };
        await AvanzaAsync(TimeSpan.FromMinutes(1));
        await AvanzaAsync(TimeSpan.FromMinutes(20));

        Assert.Equal(ScanRequestResult.Accepted, _scheduler.RequestImmediateScan([2]));
        await AttendiCheAspettiAsync();
        await AvanzaAsync(TimeSpan.FromMinutes(40));

        Assert.Equal(3, _runner.Inizi.Count);
        Assert.Equal([1, 2], Assert.IsType<int[]>(_runner.Reti[2]));
        Assert.Equal(TimeSpan.FromHours(1), _runner.Inizi[2] - _runner.Inizi[0]);
    }

    private sealed class FakeRunner(FakeTimeProvider time) : IScanRunner
    {
        private readonly Lock _lock = new();
        private TaskCompletionSource _blocco = CompletedSource();
        private readonly TaskCompletionSource _iniziato = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _inCorso;
        private Dictionary<int, TimeSpan> _intervalli = new() { [1] = TimeSpan.FromMinutes(60) };

        public List<DateTimeOffset> Inizi { get; } = [];

        /// <summary>Le reti passate a ogni ciclo: null per tutte le reti attive.</summary>
        public List<int[]?> Reti { get; } = [];

        public int Interrotti { get; private set; }

        public int MassimoContemporanei { get; private set; }

        /// <summary>Gli intervalli delle reti attive; all'inizio la sola rete 1, ogni ora.</summary>
        public Dictionary<int, TimeSpan> Intervalli
        {
            get
            {
                lock (_lock)
                {
                    return new(_intervalli);
                }
            }

            set
            {
                lock (_lock)
                {
                    _intervalli = new(value);
                }
            }
        }

        /// <summary>Lo stesso intervallo per tutte le reti attive.</summary>
        public TimeSpan Intervallo
        {
            set => Intervalli = Intervalli.Keys.ToDictionary(k => k, _ => value);
        }

        public void Blocca() => _blocco = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Sblocca() => _blocco.TrySetResult();

        public Task AttendiInizioAsync() => _iniziato.Task.WaitAsync(s_attesa);

        public Task MarkInterruptedAsync(CancellationToken cancellationToken)
        {
            Interrotti++;
            return Task.CompletedTask;
        }

        public async Task RunCycleAsync(IReadOnlyCollection<int>? networkIds, CancellationToken cancellationToken)
        {
            lock (_lock)
            {
                Inizi.Add(time.GetUtcNow());
                Reti.Add(networkIds?.ToArray());
                MassimoContemporanei = Math.Max(MassimoContemporanei, ++_inCorso);
            }

            _iniziato.TrySetResult();
            await _blocco.Task.WaitAsync(cancellationToken);
            lock (_lock)
            {
                _inCorso--;
            }
        }

        public Task<IReadOnlyDictionary<int, TimeSpan>> GetIntervalsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<int, TimeSpan>>(Intervalli);

        private static TaskCompletionSource CompletedSource()
        {
            var source = new TaskCompletionSource();
            source.SetResult();
            return source;
        }
    }
}
