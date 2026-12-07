using HidSharp;

namespace MonitorBateria.Devices.Mouse;

/// <summary>Canal HID real, aberto só para leitura na coleção de eventos do X11.</summary>
public sealed class HidSharpChannel : IHidChannel
{
    private readonly HidStream _stream;
    private readonly byte[] _buffer;

    private HidSharpChannel(HidStream stream, int length)
    {
        _stream = stream;
        _buffer = new byte[length];
    }

    /// <summary>Abre a coleção de eventos do aparelho com esse PID; <c>null</c> se não estiver conectado.</summary>
    public static IHidChannel? Open(int pid)
    {
        var device = DeviceList.Local.GetHidDevices(AttackSharkProtocol.VendorId, pid).FirstOrDefault(IsEventsCollection);
        if (device is null || !device.TryOpen(out HidStream stream)) return null;
        return new HidSharpChannel(stream, device.GetMaxInputReportLength());
    }

    private static bool IsEventsCollection(HidDevice d)
    {
        try
        {
            return d.GetMaxInputReportLength() > 0 && d.GetReportDescriptor().DeviceItems
                .SelectMany(i => i.Usages.GetAllValues())
                .Any(u => u >> 16 == AttackSharkProtocol.EventsUsagePage);
        }
        catch (Exception) { return false; }
    }

    public byte[]? ReadReport(TimeSpan timeout)
    {
        _stream.ReadTimeout = (int)timeout.TotalMilliseconds;
        try
        {
            int n = _stream.Read(_buffer, 0, _buffer.Length);
            return _buffer[..n];
        }
        catch (TimeoutException) { return null; }
    }

    public void Dispose() => _stream.Dispose();
}
