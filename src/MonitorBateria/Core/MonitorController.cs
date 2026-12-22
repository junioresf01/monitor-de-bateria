namespace MonitorBateria.Core;

/// <summary>
/// Lê as fontes em paralelo; falha ou travamento em uma não afeta a outra.
/// Cada leitura tem um limite de tempo: uma fonte travada vira "sem leitura" em vez de congelar a faixa.
/// Uma fonte <c>null</c> é um aparelho escondido pela configuração e aparece como <c>null</c> no resultado.
/// Também acompanha cada aparelho num <see cref="BatteryEstimator"/> e expõe as linhas do menu em <see cref="MenuLines"/>.
/// </summary>
public sealed class MonitorController(
    IBatterySource? mouse,
    IBatterySource? headset,
    TimeSpan? readTimeout = null,
    int lowThreshold = StripPresenter.LowThreshold,
    Func<DateTimeOffset>? clock = null,
    IEstimateStore? store = null)
{
    private readonly TimeSpan _timeout = readTimeout ?? TimeSpan.FromSeconds(30);
    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.Now);
    private readonly Tracked? _mouseTrack = mouse is null ? null : new("Mouse", store);
    private readonly Tracked? _headsetTrack = headset is null ? null : new("Fone", store);

    /// <summary>Estimador de um aparelho, carregado do store e salvo nele quando o estado muda.</summary>
    private sealed class Tracked
    {
        private readonly string _name;
        private readonly IEstimateStore? _store;
        private readonly BatteryEstimator _estimator;
        private EstimatorState? _saved;

        public Tracked(string name, IEstimateStore? store)
        {
            _name = name;
            _store = store;
            _saved = store?.Load(name);
            _estimator = new(_saved);
        }

        public string Line(BatteryReading? reading, DateTimeOffset now)
        {
            if (reading is { Percent: < 0 or > 100 }) reading = null;
            _estimator.Add(reading is { IsStale: true } ? null : reading, now); // repouso não conta como uso
            if (_store is not null && _estimator.State is { } s && s != _saved)
            {
                _store.Save(_name, s);
                _saved = s;
            }
            return EstimateText.Line(_name, reading, _estimator.Estimate());
        }
    }

    /// <summary>Linhas de estimativa para o menu do botão direito, uma por aparelho visível.</summary>
    public IReadOnlyList<string> MenuLines { get; private set; } = [];

    /// <summary>Leituras cruas da última atualização (para o registro de diagnóstico).</summary>
    public BatteryReading? LastMouse { get; private set; }
    public BatteryReading? LastHeadset { get; private set; }

    public async Task<(DeviceDisplay? Mouse, DeviceDisplay? Headset)> RefreshAsync(CancellationToken ct)
    {
        var m = Read(mouse, ct);
        var h = Read(headset, ct);
        var (mr, hr) = (await m, await h);
        (LastMouse, LastHeadset) = (mr, hr);

        var now = _clock();
        var lines = new List<string>(2);
        if (_mouseTrack is not null) lines.Add(_mouseTrack.Line(mr, now));
        if (_headsetTrack is not null) lines.Add(_headsetTrack.Line(hr, now));
        MenuLines = lines;

        return (Display(mouse, mr), Display(headset, hr));
    }

    private DeviceDisplay? Display(IBatterySource? source, BatteryReading? reading) =>
        source is null ? null : StripPresenter.Present(reading, lowThreshold);

    private async Task<BatteryReading?> Read(IBatterySource? source, CancellationToken ct) =>
        source is null ? null : await SafeRead(source, ct);

    private async Task<BatteryReading?> SafeRead(IBatterySource source, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(_timeout);
        try { return await source.ReadAsync(cts.Token).WaitAsync(_timeout, ct); }
        catch (Exception) when (!ct.IsCancellationRequested) { return null; }
    }
}
