using System.Globalization;

namespace MonitorBateria.Core;

/// <summary>Monta a linha do registro de diagnóstico de uma atualização.</summary>
public static class DiagnosticLine
{
    public static string Format(
        DateTimeOffset time, string? mouseTrace, BatteryReading? mouse, bool showMouse, BatteryReading? headset, bool showHeadset)
    {
        var devices = new List<string>(2);
        if (showMouse)
            devices.Add($"mouse {mouseTrace} → {StripPresenter.Present(mouse).Text}{(mouse is { IsStale: true } ? " (repouso)" : "")}");
        if (showHeadset) devices.Add($"fone {StripPresenter.Present(headset).Text}");
        return $"{time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} {string.Join(" · ", devices)}";
    }
}
