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
