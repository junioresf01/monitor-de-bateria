using Microsoft.Win32;

namespace MonitorBateria.Startup;

/// <summary>
/// Remove o que o app deixa no PC: a entrada de iniciar com o Windows, a chave do app no Registro
/// e os arquivos indicados (config.json, MonitorBateria.log). O .exe fica.
/// Cada passo é independente: um falhar não impede os outros, e nada lança exceção.
/// </summary>
public static class Uninstaller
{
    public static void Run(StartupRegistration startup, RegistryKey parent, string appKeyName, IEnumerable<string> files)
    {
        Try(startup.Disable);
        Try(() => parent.DeleteSubKeyTree(appKeyName, throwOnMissingSubKey: false));
        foreach (var f in files) Try(() => File.Delete(f));
    }

    private static void Try(Action step)
    {
        try { step(); } catch (Exception) { }
    }
}
