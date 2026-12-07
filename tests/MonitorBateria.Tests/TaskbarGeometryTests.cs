using System.Drawing;
using MonitorBateria.Ui;

namespace MonitorBateria.Tests;

public class TaskbarGeometryTests
{
    [Fact]
    public void Bounds_EndJustLeftOfTray()
    {
        var r = TaskbarGeometry.ComputeStripBounds(new(0, 1032, 1920, 48), new(1700, 1032, 220, 48), new(120, 24));
        Assert.Equal(new Rectangle(1700 - 4 - 120, 1032 + 12, 120, 24), r);
    }

    [Fact]
    public void Bounds_FollowTaskbarHeightChange()
    {
        var r = TaskbarGeometry.ComputeStripBounds(new(0, 1008, 1920, 72), new(1700, 1008, 220, 72), new(120, 24));
        Assert.Equal(1008 + 24, r.Y);
    }
}
