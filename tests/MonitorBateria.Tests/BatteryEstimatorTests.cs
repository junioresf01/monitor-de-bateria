using MonitorBateria.Core;

namespace MonitorBateria.Tests;

public class BatteryEstimatorTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 8, 20, 0, 0, TimeSpan.Zero);

    /// <summary>Uma leitura por minuto, de <paramref name="from"/> até <paramref name="to"/>%, ao longo de <paramref name="minutes"/> min.</summary>
    private static DateTimeOffset Drain(BatteryEstimator e, DateTimeOffset start, int from, int to, int minutes)
    {
        for (int i = 0; i <= minutes; i++)
            e.Add(new BatteryReading(from - (from - to) * i / minutes, false), start.AddMinutes(i));
        return start.AddMinutes(minutes);
    }

    [Fact]
    public void NoReadings_IsUnavailable()
        => Assert.Equal(EstimateKind.Unavailable, new BatteryEstimator().Estimate().Kind);

    [Fact]
    public void LastReadingNull_IsUnavailable()
    {
        var e = new BatteryEstimator();
        Drain(e, T0, 40, 30, 120);
        e.Add(null, T0.AddMinutes(121));
        Assert.Equal(EstimateKind.Unavailable, e.Estimate().Kind);
    }

    [Fact]
    public void Charging_IsCharging()
    {
        var e = new BatteryEstimator();
        e.Add(new BatteryReading(64, true), T0);
        Assert.Equal(EstimateKind.Charging, e.Estimate().Kind);
    }

    [Fact]
    public void TooLittleTime_IsCalculating()
    {
        var e = new BatteryEstimator();
        Drain(e, T0, 40, 30, 20); // 10% em 20 min: queda suficiente, tempo não
        Assert.Equal(EstimateKind.Calculating, e.Estimate().Kind);
    }

    [Fact]
    public void TooLittleDrop_IsCalculating()
    {
        var e = new BatteryEstimator();
        Drain(e, T0, 40, 38, 90); // 2% em 90 min
        Assert.Equal(EstimateKind.Calculating, e.Estimate().Kind);
    }

    [Fact]
    public void SteadyDrain_EstimatesRemaining()
    {
        var e = new BatteryEstimator();
        Drain(e, T0, 40, 30, 120); // 5%/h; restam 30% → 6 h
        var est = e.Estimate();
        Assert.Equal(EstimateKind.Remaining, est.Kind);
        Assert.Equal(6.0, est.Remaining!.Value.TotalHours, precision: 1);
    }

    [Fact]
    public void ChargingResetsHistory()
    {
        var e = new BatteryEstimator();
        var t = Drain(e, T0, 40, 30, 120);
        e.Add(new BatteryReading(50, true), t.AddMinutes(1));
        e.Add(new BatteryReading(100, false), t.AddMinutes(60));
        Assert.Equal(EstimateKind.Calculating, e.Estimate().Kind);
    }

    [Fact]
    public void JumpUpWithoutChargingFlag_ResetsHistory()
    {
        var e = new BatteryEstimator();
        var t = Drain(e, T0, 40, 30, 120);
        e.Add(new BatteryReading(90, false), t.AddMinutes(1)); // carregou longe do PC
        Assert.Equal(EstimateKind.Calculating, e.Estimate().Kind);
    }

    [Fact]
    public void SmallOscillation_DoesNotReset()
    {
        var e = new BatteryEstimator();
        var t = Drain(e, T0, 40, 30, 120);
        e.Add(new BatteryReading(31, false), t.AddMinutes(1)); // 30 → 31: ruído
        Assert.Equal(EstimateKind.Remaining, e.Estimate().Kind);
    }

    [Fact]
    public void TimeTurnedOff_IsNotCountedAsUse()
    {
        var e = new BatteryEstimator();
        var t = Drain(e, T0, 40, 35, 60);              // 5% em 1 h de uso
        e.Add(null, t.AddMinutes(1));                    // desligado por 10 h
        Drain(e, t.AddHours(10), 35, 30, 60);            // mais 5% em 1 h de uso
        var est = e.Estimate();
        Assert.Equal(EstimateKind.Remaining, est.Kind);
        Assert.Equal(6.0, est.Remaining!.Value.TotalHours, precision: 0); // ~5%/h, não 10%/12 h
    }

    [Fact]
    public void OnlyRecentWindowCounts()
    {
        var e = new BatteryEstimator();
        var t = Drain(e, T0, 90, 80, 300);   // 2%/h por 5 h
        Drain(e, t, 80, 50, 180);            // depois 10%/h por 3 h
        Assert.Equal(5.0, e.Estimate().Remaining!.Value.TotalHours, precision: 0); // 50% a 10%/h
    }
}

public class EstimateTextTests
{
    [Theory]
    [InlineData(18 * 60 + 10, "~18 h")]
    [InlineData(2 * 60 + 40, "~3 h")]
    [InlineData(119, "~2 h")]
    [InlineData(100, "~1 h 30 min")]
    [InlineData(60, "~1 h")]
    [InlineData(40, "~30 min")]
    [InlineData(5, "~30 min")]
    public void Duration_RoundsToHoursOrHalfHours(int minutes, string expected)
        => Assert.Equal(expected, EstimateText.Duration(TimeSpan.FromMinutes(minutes)));

    [Fact]
    public void Line_Remaining()
        => Assert.Equal("Fone: 30% · ~1 h 30 min", EstimateText.Line("Fone", new BatteryReading(30, false),
            new BatteryEstimate(EstimateKind.Remaining, TimeSpan.FromMinutes(100))));

    [Fact]
    public void Line_Calculating()
        => Assert.Equal("Fone: 30% · calculando…", EstimateText.Line("Fone", new BatteryReading(30, false),
            new BatteryEstimate(EstimateKind.Calculating)));

    [Fact]
    public void Line_Charging()
        => Assert.Equal("Mouse: ⚡64% · carregando", EstimateText.Line("Mouse", new BatteryReading(64, true),
            new BatteryEstimate(EstimateKind.Charging)));

    [Fact]
    public void Line_Unavailable()
        => Assert.Equal("Fone: sem leitura", EstimateText.Line("Fone", null, new BatteryEstimate(EstimateKind.Unavailable)));
}
