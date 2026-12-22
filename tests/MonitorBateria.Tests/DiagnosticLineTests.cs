using MonitorBateria.Core;

namespace MonitorBateria.Tests;

public class DiagnosticLineTests
{
    private static readonly DateTimeOffset T = new(2026, 12, 11, 19, 23, 52, TimeSpan.Zero);

    [Fact]
    public void Format_Both()
        => Assert.Equal(
            "2026-12-11 19:23:52 mouse FA60 [03 55 40 03 64, 03 55 40 03 64] → ⚡100% · fone 80%",
            DiagnosticLine.Format(T, "FA60 [03 55 40 03 64, 03 55 40 03 64]", new(100, true), true, new(80, false), true));

    [Fact]
    public void Format_NullReadings()
        => Assert.Equal(
            "2026-12-11 19:23:52 mouse não encontrado → -- · fone --",
            DiagnosticLine.Format(T, "não encontrado", null, true, null, true));

    [Fact]
    public void Format_HiddenMouse()
        => Assert.Equal(
            "2026-12-11 19:23:52 fone 80%",
            DiagnosticLine.Format(T, null, null, false, new(80, false), true));

    [Fact]
    public void Format_Stale()
        => Assert.Contains("mouse FA60 [] → 100% (repouso)",
            DiagnosticLine.Format(T, "FA60 []", new(100, false, true), true, new(80, false), true));
}
