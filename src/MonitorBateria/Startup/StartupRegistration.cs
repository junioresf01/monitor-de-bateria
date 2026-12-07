using Microsoft.Win32;

namespace MonitorBateria.Startup;

/// <summary>Liga/desliga o início com o Windows numa chave Run (HKCU\...\CurrentVersion\Run no app).</summary>
public sealed class StartupRegistration(RegistryKey runKey, string valueName, string exePath)
{
    public bool IsEnabled => runKey.GetValue(valueName) is string;

    public void Enable() => runKey.SetValue(valueName, $"\"{exePath}\"");

    public void Disable() => runKey.DeleteValue(valueName, throwOnMissingValue: false);
}
