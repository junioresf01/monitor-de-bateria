namespace MonitorBateria.Devices.Mouse;

public interface IHidChannel : IDisposable
{
    /// <summary>Próximo input report, ou <c>null</c> se nada chegar dentro de <paramref name="timeout"/>.</summary>
    byte[]? ReadReport(TimeSpan timeout);
}
