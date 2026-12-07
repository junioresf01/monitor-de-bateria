namespace MonitorBateria.Core;

/// <summary>
/// Lê as duas fontes em paralelo; falha ou travamento em uma não afeta a outra.
/// Cada leitura tem um limite de tempo: uma fonte travada vira "sem leitura" em vez de congelar a faixa.
/// </summary>
public sealed class MonitorController(IBatterySource mouse, IBatterySource headset, TimeSpan? readTimeout = null)
{
    private readonly TimeSpan _timeout = readTimeout ?? TimeSpan.FromSeconds(30);

    public async Task<(DeviceDisplay Mouse, DeviceDisplay Headset)> RefreshAsync(CancellationToken ct)
    {
        var m = SafeRead(mouse, ct);
        var h = SafeRead(headset, ct);
        return (StripPresenter.Present(await m), StripPresenter.Present(await h));
    }

    private async Task<BatteryReading?> SafeRead(IBatterySource source, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(_timeout);
        try { return await source.ReadAsync(cts.Token).WaitAsync(_timeout, ct); }
        catch (Exception) when (!ct.IsCancellationRequested) { return null; }
    }
}
