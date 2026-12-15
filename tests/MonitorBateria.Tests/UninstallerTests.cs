using Microsoft.Win32;
using MonitorBateria.Startup;

namespace MonitorBateria.Tests;

public sealed class UninstallerTests : IDisposable
{
    private const string TestPath = @"Software\MonitorBateriaTestsUninstall";
    private readonly RegistryKey _parent = Registry.CurrentUser.CreateSubKey(TestPath);
    private readonly string _dir = Directory.CreateTempSubdirectory("MonitorBateriaUninstall").FullName;

    private RegistryKey? _run;

    private StartupRegistration Startup()
    {
        _run ??= _parent.CreateSubKey("Run");
        return new(_run, "MonitorBateria", @"C:\Apps\MonitorBateria.exe");
    }

    [Fact]
    public void Uninstall_AcceptsKeyPath()
    {
        // O app passa HKCU e "Software\MonitorBateria" direto.
        using (var app = _parent.CreateSubKey(@"Sub\App")) app.SetValue("FirstRunDone", 1);
        Uninstaller.Run(Startup(), _parent, @"Sub\App", Files());
        Assert.Null(_parent.OpenSubKey(@"Sub\App"));
    }

    private string[] Files() => [Path.Combine(_dir, "config.json"), Path.Combine(_dir, "MonitorBateria.log")];

    [Fact]
    public void Uninstall_RemovesEverything()
    {
        var startup = Startup();
        startup.Enable();
        using (var app = _parent.CreateSubKey("App"))
        {
            app.SetValue("FirstRunDone", 1);
            app.SetValue("Mouse.UltimoPercentual", 50);
        }
        foreach (var f in Files()) File.WriteAllText(f, "x");

        Uninstaller.Run(startup, _parent, "App", Files());

        Assert.False(startup.IsEnabled);
        Assert.Null(_parent.OpenSubKey("App"));
        Assert.All(Files(), f => Assert.False(File.Exists(f)));
    }

    [Fact]
    public void Uninstall_MissingItems_DoesNotThrow()
    {
        var startup = Startup();
        Uninstaller.Run(startup, _parent, "App", Files());
        Uninstaller.Run(startup, _parent, "App", Files());
    }

    public void Dispose()
    {
        _run?.Dispose();
        _parent.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(TestPath, throwOnMissingSubKey: false);
        Directory.Delete(_dir, recursive: true);
    }
}
