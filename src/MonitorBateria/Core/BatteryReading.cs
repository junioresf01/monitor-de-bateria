namespace MonitorBateria.Core;

/// <summary>Uma leitura válida de bateria. Ausência de leitura é representada por <c>null</c>.</summary>
public sealed record BatteryReading(int Percent, bool IsCharging);
