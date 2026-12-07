using System.Globalization;
using MonitorBateria.Core;
using Windows.Devices.Bluetooth;

namespace MonitorBateria.Devices.Headset;

/// <summary>
/// Lê a bateria que o fone informa pelo Bluetooth (serviço Hands-Free AG, UUID 111E), mesmo com o áudio no dongle.
/// A conexão é conferida pelo endereço Bluetooth, porque o Windows guarda o último percentual com o fone desligado.
/// </summary>
public sealed class BluetoothHeadsetSource(string deviceNameContains = "Baseus AeQur GH02") : IBatterySource
{
    private const string HandsFreeAgService = "{0000111E-0000-1000-8000-00805F9B34FB}";

    public Task<BatteryReading?> ReadAsync(CancellationToken ct) => Task.Run(async () =>
    {
        try
        {
            var id = PnpDevices.PresentIds("BTHENUM").FirstOrDefault(i =>
                i.Contains(HandsFreeAgService, StringComparison.OrdinalIgnoreCase) &&
                PnpDevices.Property(i, PnpDevices.FriendlyName) is string name &&
                name.Contains(deviceNameContains, StringComparison.OrdinalIgnoreCase));
            if (id is null || AddressFromInstanceId(id) is not ulong address) return null;

            var battery = PnpDevices.Property(id, PnpDevices.BluetoothBattery);
            using var device = await BluetoothDevice.FromBluetoothAddressAsync(address).AsTask(ct);
            object? connected = device is null ? null : device.ConnectionStatus == BluetoothConnectionStatus.Connected;
            return HeadsetReadingFactory.Create(battery, connected);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return null;
        }
    }, ct);

    /// <summary>"...&amp;F44EFD0001F8_C00000000" → 0xF44EFD0001F8.</summary>
    internal static ulong? AddressFromInstanceId(string instanceId)
    {
        int end = instanceId.LastIndexOf('_');
        if (end < 12) return null;
        var hex = instanceId.Substring(end - 12, 12);
        return ulong.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var a) ? a : null;
    }
}
