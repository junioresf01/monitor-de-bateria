using Microsoft.Win32;
using MonitorBateria.Core;
using MonitorBateria.Devices.Headset;
using MonitorBateria.Devices.Mouse;
using MonitorBateria.Startup;
using MonitorBateria.Ui;

namespace MonitorBateria;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "MonitorBateria.SingleInstance", out bool isFirstInstance);
        if (!isFirstInstance) return;

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => System.Diagnostics.Debug.WriteLine($"MonitorBateria: {e.Exception}");

        using var runKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        using var appKey = Registry.CurrentUser.CreateSubKey(@"Software\MonitorBateria");
        var startup = new StartupRegistration(runKey, "MonitorBateria", Environment.ProcessPath!);
        if (appKey.GetValue("FirstRunDone") is null)
        {
            startup.Enable();
            appKey.SetValue("FirstRunDone", 1);
        }

        var config = AppConfigLoader.Load(Path.Combine(AppContext.BaseDirectory, "config.json"));
        var mouseSource = config.Mouse ? new AttackSharkMouseSource() : null;
        bool showHeadset = config.Fone is { Length: > 0 };
        var log = new DiagnosticLog(Path.Combine(AppContext.BaseDirectory, "MonitorBateria.log"));
        var controller = new MonitorController(
            mouseSource,
            config.Fone is { Length: > 0 } fone ? new BluetoothHeadsetSource(fone) : null,
            lowThreshold: config.LimiteVermelho,
            store: new RegistryEstimateStore(appKey));
        using var form = new StripForm(config.Mouse, showHeadset) { StartupChecked = startup.IsEnabled };
        form.StartupToggled += (_, on) => SafeUi.Try(() => { if (on) startup.Enable(); else startup.Disable(); });
        form.ExitRequested += (_, _) => Application.Exit();
        // Abre o MonitorBateria.log no programa padrão (Bloco de Notas); sem o arquivo ainda, abre a pasta.
        form.OpenLogRequested += (_, _) => SafeUi.Try(() =>
        {
            string target = File.Exists(log.Path) ? log.Path : AppContext.BaseDirectory;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        });

        bool refreshing = false;
        async void Refresh()
        {
            if (refreshing) return;
            refreshing = true;
            try
            {
                var (mouse, headset) = await controller.RefreshAsync(CancellationToken.None);
                SafeUi.Try(() => log.Write(DiagnosticLine.Format(
                    DateTimeOffset.Now, mouseSource?.LastTrace, controller.LastMouse, config.Mouse, controller.LastHeadset, showHeadset)));
                if (!form.IsDisposed)
                {
                    form.UpdateDisplay(mouse, headset);
                    form.SetInfoLines(controller.MenuLines);
                }
            }
            finally { refreshing = false; }
        }

        using var timer = new System.Windows.Forms.Timer { Interval = config.AtualizarACadaSegundos * 1000 };
        timer.Tick += (_, _) => Refresh();
        form.UninstallRequested += (_, _) =>
        {
            // Para tudo antes de apagar, para uma atualização não recriar o log.
            timer.Stop();
            log.Enabled = false;
            // Caminho completo a partir de HKCU: nenhum passo depende de abrir outra chave antes.
            Uninstaller.Run(startup, Registry.CurrentUser, @"Software\MonitorBateria",
            [
                Path.Combine(AppContext.BaseDirectory, "config.json"),
                Path.Combine(AppContext.BaseDirectory, "MonitorBateria.log"),
            ]);
            Application.Exit();
        };
        form.Shown += (_, _) => { Refresh(); timer.Start(); };
        Application.Run(form);
    }
}
