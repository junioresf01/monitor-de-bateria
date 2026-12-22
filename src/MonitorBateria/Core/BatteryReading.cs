namespace MonitorBateria.Core;

/// <summary>
/// Uma leitura de bateria. Ausência de leitura é representada por <c>null</c>.
/// <paramref name="IsStale"/>: valor antigo repetido porque o aparelho está presente mas mudo
/// (mouse em repouso); aparece em cinza e não entra na estimativa.
/// </summary>
public sealed record BatteryReading(int Percent, bool IsCharging, bool IsStale = false);
