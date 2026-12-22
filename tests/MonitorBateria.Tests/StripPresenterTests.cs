using MonitorBateria.Core;

namespace MonitorBateria.Tests;

public class StripPresenterTests
{
    [Theory]
    [InlineData(87, false, "87%", StripColor.Normal)]
    [InlineData(21, false, "21%", StripColor.Normal)]
    [InlineData(20, false, "20%", StripColor.Low)]
    [InlineData(5, true, "⚡5%", StripColor.Low)]
    [InlineData(87, true, "⚡87%", StripColor.Normal)]
    [InlineData(100, false, "100%", StripColor.Normal)]
    [InlineData(0, false, "0%", StripColor.Low)]
    public void Present_FormatsAndColors(int pct, bool chg, string text, StripColor color)
        => Assert.Equal(new DeviceDisplay(text, color), StripPresenter.Present(new BatteryReading(pct, chg)));

    [Theory]
    [InlineData(30, StripColor.Low)]
    [InlineData(31, StripColor.Normal)]
    public void Present_UsesConfiguredThreshold(int pct, StripColor color)
        => Assert.Equal(color, StripPresenter.Present(new BatteryReading(pct, false), lowThreshold: 30).Color);

    [Fact]
    public void Present_Null_IsUnavailable()
        => Assert.Equal(new DeviceDisplay("--", StripColor.Unavailable), StripPresenter.Present(null));

    [Theory]
    [InlineData(101)]
    [InlineData(-1)]
    [InlineData(255)]
    public void Present_TreatsOutOfRangeAsUnavailable(int pct)
        => Assert.Equal(new DeviceDisplay("--", StripColor.Unavailable), StripPresenter.Present(new BatteryReading(pct, false)));

    [Fact]
    public void Present_Stale_NoBoltGray()
        => Assert.Equal(new DeviceDisplay("88%", StripColor.Unavailable), StripPresenter.Present(new BatteryReading(88, true, true)));

    [Fact]
    public void Present_Stale_LowIsGray()
        => Assert.Equal(new DeviceDisplay("10%", StripColor.Unavailable), StripPresenter.Present(new BatteryReading(10, false, true)));
}
