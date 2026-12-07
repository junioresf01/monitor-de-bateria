using MonitorBateria.Ui;

namespace MonitorBateria.Tests;

public class SafeUiTests
{
    [Fact]
    public void Try_SwallowsException_AndReportsFailure()
        => Assert.False(SafeUi.Try(() => throw new System.ComponentModel.Win32Exception("GDI")));

    [Fact]
    public void Try_RunsAction_AndReportsSuccess()
    {
        bool ran = false;
        Assert.True(SafeUi.Try(() => ran = true));
        Assert.True(ran);
    }
}
