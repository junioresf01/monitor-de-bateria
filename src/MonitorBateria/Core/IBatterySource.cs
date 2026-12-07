namespace MonitorBateria.Core;

public interface IBatterySource
{
    /// <summary>Lê a bateria; <c>null</c> quando não há leitura confiável.</summary>
    Task<BatteryReading?> ReadAsync(CancellationToken ct);
}
