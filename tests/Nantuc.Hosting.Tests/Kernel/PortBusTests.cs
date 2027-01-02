using Nantuc.Common;
using Nantuc.Kernel.PortBusSystem;

namespace Nantuc.Tests.Kernel;

/// <summary>
/// Секторная арифметика и маршрутизация <see cref="PortBus"/>.
/// </summary>
public class PortBusTests
{
    [Fact]
    public void Constructor_ComputesSectorGeometry()
    {
        var bus = new PortBus(PortSize.B64, DevicePortSize.B8);

        Assert.Equal(64UL, bus.TotalPorts);
        Assert.Equal(8U, bus.PortsOnDevice);
        Assert.Equal(8U, bus.SectorCount);
    }

    [Fact]
    public void Constructor_RejectsInvalidSizes()
    {
        Assert.Throws<ArgumentException>(() => new PortBus(default, DevicePortSize.B8));
        Assert.Throws<ArgumentException>(() => new PortBus(PortSize.B64, default));
        Assert.Throws<ArgumentException>(() => new PortBus(PortSize.B64, DevicePortSize.B128));
    }

    [Fact]
    public void RegisterDevice_RejectsNullAndBusySector()
    {
        var bus = new PortBus(PortSize.B64, DevicePortSize.B8);
        var device = new FakePortController();

        Assert.Throws<ArgumentNullException>(() => bus.RegisterDevice(null!, 0));
        Assert.True(bus.RegisterDevice(device, 0));
        Assert.False(bus.RegisterDevice(new FakePortController(), 0));
        Assert.False(bus.RegisterDevice(new FakePortController(), bus.SectorCount));
    }

    [Fact]
    public void ReadPort_RoutesSectorAndOffset()
    {
        var bus = new PortBus(PortSize.B64, DevicePortSize.B8);
        var device = new FakePortController { ValueToRead = 0x5A };
        bus.RegisterDevice(device, 2);

        var result = bus.ReadPort(2 * 8 + 3);

        Assert.Equal(0x5A, result.Data);
        Assert.Equal(BiosStatus.Success, result.Status);
    }

    [Fact]
    public void WritePort_RoutesOffsetAndKeepsValue()
    {
        var bus = new PortBus(PortSize.B64, DevicePortSize.B8);
        var device = new FakePortController();
        bus.RegisterDevice(device, 2);

        var result = bus.WritePort(2 * 8 + 3, 0xA5);

        Assert.Equal(BiosStatus.Success, result);
        Assert.Equal(3UL, device.LastWrittenOffset);
        Assert.Equal(0xA5, device.LastWrittenValue);
    }

    [Fact]
    public void MissingDevice_ReportsNullDeviceStatuses()
    {
        var bus = new PortBus(PortSize.B64, DevicePortSize.B8);

        Assert.Equal(BiosStatus.NullDeviceInput, bus.ReadPort(0).Status);
        Assert.Equal(BiosStatus.NullDeviceOutput, bus.WritePort(0, 1));
        Assert.False(bus.WakeProcessor(0));
    }

    [Fact]
    public void OutOfRangeAddress_ReportsNullDeviceStatuses()
    {
        var bus = new PortBus(PortSize.B64, DevicePortSize.B8);
        bus.RegisterDevice(new FakePortController(), 0);

        Assert.Equal(BiosStatus.NullDeviceInput, bus.ReadPort(bus.TotalPorts).Status);
        Assert.Equal(BiosStatus.NullDeviceOutput, bus.WritePort(bus.TotalPorts, 1));
    }

    [Fact]
    public void WakeProcessor_WakesDeviceByAnyAddressInSector()
    {
        var bus = new PortBus(PortSize.B64, DevicePortSize.B8);
        var device = new FakePortController();
        bus.RegisterDevice(device, 3);

        Assert.True(bus.WakeProcessor(3 * 8));
        Assert.True(bus.WakeProcessor(3 * 8 + 7));
        Assert.Equal(2, device.WakeCount);
    }

    [Fact]
    public void HasDevice_ChecksPresenceWithoutCallingDevice()
    {
        var bus = new PortBus(PortSize.B64, DevicePortSize.B8);
        var device = new FakePortController();
        bus.RegisterDevice(device, 2);

        Assert.True(bus.HasDevice(2 * 8));
        Assert.True(bus.HasDevice(2 * 8 + 7));
        Assert.False(bus.HasDevice(3 * 8));
        Assert.False(bus.HasDevice(bus.TotalPorts));
        Assert.Equal(0, device.ReadCount);
        Assert.Equal(0, device.WriteCount);
        Assert.Equal(0, device.WakeCount);
    }

    [Fact]
    public void UnregisterDevice_FreesSectorAndIgnoresOutOfRange()
    {
        var bus = new PortBus(PortSize.B64, DevicePortSize.B8);
        bus.RegisterDevice(new FakePortController(), 1);

        bus.UnregisterDevice(1);
        bus.UnregisterDevice(bus.SectorCount);

        Assert.True(bus.IsFreeSector(1));
        Assert.False(bus.IsFreeSector(bus.SectorCount));
    }
}
