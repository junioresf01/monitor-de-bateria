using MonitorBateria.Core;

namespace MonitorBateria.Devices.Mouse;

/// <summary>
/// Escuta as mensagens de bateria que o mouse envia sozinho (~a cada 2 s).
/// Tenta o cabo primeiro (no cabo o receptor fica mudo) e depois o receptor.
/// Só aceita um valor que chegue duas vezes seguidas, para descartar a mensagem falsa de conexão.
/// </summary>
public sealed class AttackSharkMouseSource(Func<int, IHidChannel?> openByPid) : IBatterySource
{
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);
    private const int MaxReports = 8;

    public AttackSharkMouseSource() : this(HidSharpChannel.Open) { }

    public Task<BatteryReading?> ReadAsync(CancellationToken ct) => Task.Run(() =>
        ReadFrom(AttackSharkProtocol.WiredPid, ct) ?? ReadFrom(AttackSharkProtocol.ReceiverPid, ct), ct);

    private BatteryReading? ReadFrom(int pid, CancellationToken ct)
    {
        try
        {
            using var channel = openByPid(pid);
            if (channel is null) return null;
            BatteryReading? previous = null;
            for (int i = 0; i < MaxReports && !ct.IsCancellationRequested; i++)
            {
                var report = channel.ReadReport(ReadTimeout);
                if (report is null) return null;
                var reading = AttackSharkProtocol.ParseBatteryResponse(report);
                if (reading is null) continue;
                if (reading == previous) return reading;
                previous = reading;
            }
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or TimeoutException)
        {
            return null;
        }
    }
}
