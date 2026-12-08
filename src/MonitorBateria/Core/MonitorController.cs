namespace MonitorBateria.Core;

/// <summary>
/// Lê as fontes em paralelo; falha ou travamento em uma não afeta a outra.
/// Cada leitura tem um limite de tempo: uma fonte travada vira "sem leitura" em vez de congelar a faixa.
/// Uma fonte <c>null</c> é um aparelho escondido pela configuração e aparece como <c>null</c> no resultado.
/// </summary>
public sealed class MonitorController(
    IBatterySource? mouse,
    IBatterySource? headset,
    TimeSpan? readTimeout = null,
    int lowThreshold = StripPresenter.LowThreshold)
{
    private readonly TimeSpan _timeout = readTimeout ?? TimeSpan.FromSeconds(30);

    public async Task<(DeviceDisplay? Mouse, DeviceDisplay? Headset)> RefreshAsync(CancellationToken ct)
    {
        var m = Read(mouse, ct);
        var h = Read(headset, ct);
        return (await m, await h);
    }

    private async Task<DeviceDisplay?> Read(IBatterySource? source, CancellationToken ct) =>
        source is null ? null : StripPresenter.Present(await SafeRead(source, ct), lowThreshold);

    private async Task<BatteryReading?> SafeRead(IBatterySource source, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(_timeout);
        try { return await source.ReadAsync(cts.Token).WaitAsync(_timeout, ct); }
        catch (Exception) when (!ct.IsCancellationRequested) { return null; }
    }
}
