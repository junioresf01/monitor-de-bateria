namespace MonitorBateria.Core;

/// <summary>Lê as duas fontes em paralelo; falha em uma não afeta a outra.</summary>
public sealed class MonitorController(IBatterySource mouse, IBatterySource headset)
{
    public async Task<(DeviceDisplay Mouse, DeviceDisplay Headset)> RefreshAsync(CancellationToken ct)
    {
        var m = SafeRead(mouse, ct);
        var h = SafeRead(headset, ct);
        return (StripPresenter.Present(await m), StripPresenter.Present(await h));
    }

    private static async Task<BatteryReading?> SafeRead(IBatterySource source, CancellationToken ct)
    {
        try { return await source.ReadAsync(ct); }
        catch (Exception e) when (e is not OperationCanceledException) { return null; }
    }
}
