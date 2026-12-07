using MonitorBateria.Core;

namespace MonitorBateria.Devices.Headset;

public static class HeadsetReadingFactory
{
    /// <summary>
    /// Converte as propriedades do Windows numa leitura. O Windows guarda o último percentual mesmo com o
    /// fone desligado, então sem conexão confirmada não há leitura. O Bluetooth não informa carregamento.
    /// </summary>
    public static BatteryReading? Create(object? batteryProperty, object? connectedProperty)
    {
        if (connectedProperty is not true) return null;
        int? pct = batteryProperty switch
        {
            byte b => b,
            int i => i,
            uint u when u <= int.MaxValue => (int)u,
            _ => null,
        };
        return pct is >= 0 and <= 100 ? new BatteryReading(pct.Value, false) : null;
    }
}
