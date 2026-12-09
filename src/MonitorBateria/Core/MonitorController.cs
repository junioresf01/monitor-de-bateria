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
    Func<DateTimeOffset>? clock = null)
{
    private readonly TimeSpan _timeout = readTimeout ?? TimeSpan.FromSeconds(30);
    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.Now);
    private readonly BatteryEstimator _mouseEstimator = new();
    private readonly BatteryEstimator _headsetEstimator = new();

    /// <summary>Linhas de estimativa para o menu do botão direito, uma por aparelho visível.</summary>
    public IReadOnlyList<string> MenuLines { get; private set; } = [];

    public async Task<(DeviceDisplay? Mouse, DeviceDisplay? Headset)> RefreshAsync(CancellationToken ct)
    {
        var m = Read(mouse, ct);
        var h = Read(headset, ct);
        var (mr, hr) = (await m, await h);

        var now = _clock();
        var lines = new List<string>(2);
        if (mouse is not null) lines.Add(Track("Mouse", _mouseEstimator, mr, now));
        if (headset is not null) lines.Add(Track("Fone", _headsetEstimator, hr, now));
        MenuLines = lines;

        return (Display(mouse, mr), Display(headset, hr));
    }

    private static string Track(string name, BatteryEstimator estimator, BatteryReading? reading, DateTimeOffset now)
    {
        if (reading is { Percent: < 0 or > 100 }) reading = null;
        estimator.Add(reading, now);
        return EstimateText.Line(name, reading, estimator.Estimate());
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
