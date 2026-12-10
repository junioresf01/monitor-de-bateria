using System.Globalization;
using Microsoft.Win32;
using MonitorBateria.Core;

namespace MonitorBateria.Startup;

/// <summary>
/// Guarda a estimativa no Registro (HKCU\Software\MonitorBateria no app), nos valores
/// "{aparelho}.UltimoPercentual" (DWORD) e "{aparelho}.PorHora" (texto invariante).
/// Falhas são engolidas: o app só fica sem a memória.
/// </summary>
public sealed class RegistryEstimateStore(RegistryKey key) : IEstimateStore
{
    public EstimatorState? Load(string device)
    {
        try
        {
            if (key.GetValue($"{device}.UltimoPercentual") is not int p || p is < 0 or > 100) return null;
            double? rate = key.GetValue($"{device}.PorHora") is string s
                && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : null;
            return new(p, rate);
        }
        catch (Exception) { return null; }
    }

    public void Save(string device, EstimatorState state)
    {
        try
        {
            key.SetValue($"{device}.UltimoPercentual", state.LastPercent, RegistryValueKind.DWord);
            if (state.PercentPerHour is { } r)
                key.SetValue($"{device}.PorHora", r.ToString("R", CultureInfo.InvariantCulture));
            else
                key.DeleteValue($"{device}.PorHora", throwOnMissingValue: false);
        }
        catch (Exception) { }
    }
}
