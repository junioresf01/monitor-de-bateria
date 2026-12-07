using MonitorBateria.Core;
using MonitorBateria.Devices.Headset;

namespace MonitorBateria.Tests;

public class HeadsetReadingFactoryTests
{
    [Fact]
    public void Create_ReadsByteValue()
        => Assert.Equal(new BatteryReading(90, false), HeadsetReadingFactory.Create((byte)90, true));

    [Fact]
    public void Create_ReadsIntValue()
        => Assert.Equal(new BatteryReading(18, false), HeadsetReadingFactory.Create(18, true));

    [Fact]
    public void Create_ReturnsNull_WhenDisconnected()
        => Assert.Null(HeadsetReadingFactory.Create((byte)90, false));

    [Fact]
    public void Create_ReturnsNull_WhenConnectionUnknown()
        => Assert.Null(HeadsetReadingFactory.Create((byte)90, null));

    [Theory]
    [InlineData(null)]
    [InlineData("90")]
    [InlineData(255)]
    [InlineData(-1)]
    public void Create_ReturnsNull_ForInvalidValues(object? v)
        => Assert.Null(HeadsetReadingFactory.Create(v, true));
}

public class BluetoothAddressTests
{
    [Fact]
    public void AddressFromInstanceId_ParsesServiceNode()
        => Assert.Equal(0xF44EFD0001F8UL, MonitorBateria.Devices.Headset.BluetoothHeadsetSource.AddressFromInstanceId(
            @"BTHENUM\{0000111E-0000-1000-8000-00805F9B34FB}_LOCALMFG&005D\9&11ACBF2C&0&F44EFD0001F8_C00000000"));

    [Fact]
    public void AddressFromInstanceId_ReturnsNull_ForUnexpectedId()
        => Assert.Null(MonitorBateria.Devices.Headset.BluetoothHeadsetSource.AddressFromInstanceId(@"BTHENUM\X_Y"));
}
