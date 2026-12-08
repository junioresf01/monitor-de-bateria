using MonitorBateria.Core;
using MonitorBateria.Devices.Mouse;

namespace MonitorBateria.Tests;

public class AttackSharkProtocolTests
{
    internal static byte[] Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mouse", name))
            .Split((char[])[' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(h => Convert.ToByte(h, 16)).ToArray();

    [Fact]
    public void Parse_ReceiverOk()
        => Assert.Equal(new BatteryReading(82, false), AttackSharkProtocol.ParseBatteryResponse(Fixture("receiver-ok.hex")));

    [Fact]
    public void Parse_WiredCharging()
        => Assert.Equal(new BatteryReading(82, true), AttackSharkProtocol.ParseBatteryResponse(Fixture("wired-charging.hex")));

    [Fact]
    public void Parse_DockCharging()
        => Assert.Equal(new BatteryReading(88, true), AttackSharkProtocol.ParseBatteryResponse(Fixture("dock-charging.hex")));

    [Fact]
    public void Parse_FullyCharged_CountsAsCharging()
        => Assert.Equal(new BatteryReading(100, true), AttackSharkProtocol.ParseBatteryResponse([0x03, 0x55, 0x40, 0x02, 0x64]));

    [Fact]
    public void Parse_Battery1MessageType()
        => Assert.Equal(new BatteryReading(50, false), AttackSharkProtocol.ParseBatteryResponse([0x03, 0x55, 0x41, 0x01, 0x32]));

    [Theory]
    [InlineData(0x55)] // X11
    [InlineData(0x56)]
    [InlineData(0x12)]
    public void Parse_AcceptsAnyAttackSharkModelCode(byte model)
        => Assert.Equal(new BatteryReading(50, true), AttackSharkProtocol.ParseBatteryResponse([0x03, model, 0x40, 0x03, 0x32]));

    [Fact]
    public void Parse_ReturnsNull_ForShortOrUnrelatedReport()
    {
        Assert.Null(AttackSharkProtocol.ParseBatteryResponse([0x01]));
        Assert.Null(AttackSharkProtocol.ParseBatteryResponse([0x03, 0x55, 0x50, 0x01, 0x52])); // confirmação de comando
    }

    [Fact]
    public void Parse_ReturnsNull_ForUnknownStatus()
        => Assert.Null(AttackSharkProtocol.ParseBatteryResponse([0x03, 0x55, 0x40, 0x09, 0x52]));
}
