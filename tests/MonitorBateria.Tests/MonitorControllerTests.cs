using Microsoft.Win32;
using MonitorBateria.Core;
using MonitorBateria.Startup;

namespace MonitorBateria.Tests;

public class MonitorControllerTests
{
    private sealed class FakeSource(Func<BatteryReading?> read) : IBatterySource
    {
        public Task<BatteryReading?> ReadAsync(CancellationToken ct) => Task.FromResult(read());
    }

    [Fact]
    public async Task Refresh_PresentsBoth()
    {
        var c = new MonitorController(new FakeSource(() => new(87, false)), new FakeSource(() => new(18, false)));
        var (mouse, headset) = await c.RefreshAsync(default);
        Assert.Equal(new DeviceDisplay("87%", StripColor.Normal), mouse);
        Assert.Equal(new DeviceDisplay("18%", StripColor.Low), headset);
    }

    [Fact]
    public async Task Refresh_SourceThrows_IsUnavailable()
    {
        var c = new MonitorController(new FakeSource(() => new(87, true)), new FakeSource(() => throw new InvalidOperationException()));
        var (mouse, headset) = await c.RefreshAsync(default);
        Assert.Equal(new DeviceDisplay("⚡87%", StripColor.Normal), mouse);
        Assert.Equal(new DeviceDisplay("--", StripColor.Unavailable), headset);
    }

    private sealed class HangingSource : IBatterySource
    {
        public Task<BatteryReading?> ReadAsync(CancellationToken ct) => new TaskCompletionSource<BatteryReading?>().Task; // nunca termina
    }

    [Fact]
    public async Task Refresh_HangingSource_TimesOutAsUnavailable()
    {
        var c = new MonitorController(new FakeSource(() => new(87, false)), new HangingSource(), TimeSpan.FromMilliseconds(200));
        var refresh = c.RefreshAsync(default);
        Assert.Same(refresh, await Task.WhenAny(refresh, Task.Delay(5000)));
        var (mouse, headset) = await refresh;
        Assert.Equal("87%", mouse!.Text);
        Assert.Equal(StripColor.Unavailable, headset!.Color);
    }

    [Fact]
    public async Task Refresh_ForeignCancellation_IsUnavailable()
    {
        var c = new MonitorController(new FakeSource(() => throw new TaskCanceledException()), new FakeSource(() => new(90, false)));
        var (mouse, _) = await c.RefreshAsync(default);
        Assert.Equal(StripColor.Unavailable, mouse!.Color);
    }

    [Fact]
    public async Task Refresh_HiddenDevice_IsNull()
    {
        var c = new MonitorController(null, new FakeSource(() => new(90, false)));
        var (mouse, headset) = await c.RefreshAsync(default);
        Assert.Null(mouse);
        Assert.Equal("90%", headset!.Text);
    }

    [Fact]
    public async Task Refresh_UsesConfiguredThreshold()
    {
        var c = new MonitorController(new FakeSource(() => new(25, false)), null, lowThreshold: 30);
        var (mouse, headset) = await c.RefreshAsync(default);
        Assert.Equal(StripColor.Low, mouse!.Color);
        Assert.Null(headset);
    }

    [Fact]
    public async Task Refresh_MouseThrows_HeadsetUnaffected()
    {
        var c = new MonitorController(new FakeSource(() => throw new IOException()), new FakeSource(() => new(90, false)));
        var (mouse, headset) = await c.RefreshAsync(default);
        Assert.Equal(StripColor.Unavailable, mouse!.Color);
        Assert.Equal(new DeviceDisplay("90%", StripColor.Normal), headset);
    }

    [Fact]
    public async Task MenuLines_OnePerVisibleDevice()
    {
        var c = new MonitorController(null, new FakeSource(() => new(90, false)));
        await c.RefreshAsync(default);
        Assert.Equal(["Fone: 90% · calculando…"], c.MenuLines);
    }

    [Fact]
    public async Task MenuLines_UseInjectedClock()
    {
        var now = new DateTimeOffset(2026, 12, 8, 20, 0, 0, TimeSpan.Zero);
        int pct = 40;
        var c = new MonitorController(new FakeSource(() => new(pct, false)), null, clock: () => now);
        for (int i = 0; i <= 120; i++)
        {
            pct = 40 - 10 * i / 120;
            now = now.AddMinutes(1);
            await c.RefreshAsync(default);
        }
        Assert.Equal(["Mouse: 30% · ~6 h"], c.MenuLines);
    }

    private sealed class FakeStore : IEstimateStore
    {
        public readonly Dictionary<string, EstimatorState> Data = [];
        public readonly List<string> Calls = [];
        public int Saves;
        public EstimatorState? Load(string device) { Calls.Add(device); return Data.GetValueOrDefault(device); }
        public void Save(string device, EstimatorState state) { Calls.Add(device); Saves++; Data[device] = state; }
    }

    [Fact]
    public async Task Store_SavedRateShownOnFirstRefresh()
    {
        var store = new FakeStore();
        store.Data["Mouse"] = new(30, 5.0);
        var c = new MonitorController(new FakeSource(() => new(30, false)), null, store: store);
        await c.RefreshAsync(default);
        Assert.Equal(["Mouse: 30% · ~6 h"], c.MenuLines);
    }

    [Fact]
    public async Task Store_SavesStateAfterRefresh()
    {
        var store = new FakeStore();
        var c = new MonitorController(new FakeSource(() => new(50, false)), null, store: store);
        await c.RefreshAsync(default);
        Assert.Equal(new EstimatorState(50, null), store.Data["Mouse"]);
    }

    [Fact]
    public async Task Store_NotTouchedForHiddenDevice()
    {
        var store = new FakeStore();
        var c = new MonitorController(null, new FakeSource(() => new(50, false)), store: store);
        await c.RefreshAsync(default);
        Assert.DoesNotContain("Mouse", store.Calls);
        Assert.Contains("Fone", store.Calls);
    }

    [Fact]
    public async Task Controller_StaleCountsAsNull()
    {
        var now = new DateTimeOffset(2026, 12, 8, 20, 0, 0, TimeSpan.Zero);
        BatteryReading next = new(40, false);
        var c = new MonitorController(new FakeSource(() => next), null, clock: () => now);
        for (int i = 0; i <= 120; i++)
        {
            next = new(40 - 10 * i / 120, false);
            now = now.AddMinutes(1);
            await c.RefreshAsync(default);
        }
        next = new(30, false, true);
        now = now.AddMinutes(1);
        await c.RefreshAsync(default);
        Assert.Equal(["Mouse: 30% · em repouso"], c.MenuLines);

        next = new(30, false);
        now = now.AddMinutes(1);
        await c.RefreshAsync(default);
        Assert.Equal(["Mouse: 30% · ~6 h"], c.MenuLines); // a velocidade não foi apagada
    }

    [Fact]
    public async Task LastReadings_Exposed()
    {
        var c = new MonitorController(new FakeSource(() => new(50, false)), null);
        await c.RefreshAsync(default);
        Assert.Equal(new BatteryReading(50, false), c.LastMouse);
        Assert.Null(c.LastHeadset);
    }

    [Fact]
    public async Task Store_SkipsUnchangedState()
    {
        var store = new FakeStore();
        var c = new MonitorController(new FakeSource(() => new(50, false)), null, store: store);
        await c.RefreshAsync(default);
        await c.RefreshAsync(default);
        Assert.Equal(1, store.Saves);
    }
}

public sealed class StartupRegistrationTests : IDisposable
{
    private const string TestPath = @"Software\MonitorBateriaTests\Run";
    private readonly RegistryKey _key = Registry.CurrentUser.CreateSubKey(TestPath);

    [Fact]
    public void Startup_EnableDisable_RoundTrip()
    {
        var s = new StartupRegistration(_key, "MonitorBateria", @"C:\Apps\MonitorBateria.exe");
        Assert.False(s.IsEnabled);
        s.Enable();
        Assert.True(s.IsEnabled);
        Assert.Equal("\"C:\\Apps\\MonitorBateria.exe\"", _key.GetValue("MonitorBateria"));
        s.Disable();
        Assert.False(s.IsEnabled);
        s.Disable(); // idempotente
    }

    public void Dispose()
    {
        _key.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\MonitorBateriaTests", throwOnMissingSubKey: false);
    }
}
