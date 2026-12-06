using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.Managers;

namespace Nantuc.Tests.Kernel;

/// <summary>
/// Идентификаторы, переиспользование слотов, смена сектора и освобождение
/// в <see cref="ManagerDevices"/>.
/// </summary>
public class ManagerDevicesTests
{
    [Fact]
    public void TryAddDevice_AssignsIdAndRegistersController()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        var device = new FakePortController();

        IdState state = manager.TryAddDevice(device, "first", 2, out int id);

        Assert.Equal(IdState.Valid, state);
        Assert.Equal(0, id);
        Assert.Equal(1, manager.Count);
        Assert.Same(device, manager.GetDevice(id));
        Assert.True(manager.TryGetDevice<FakePortController>(id, out var typed));
        Assert.Same(device, typed);

        DeviceInfo info = Assert.Single(manager.GetAllDevices());
        Assert.Equal(id, info.Id);
        Assert.Equal(2U, info.Sector);
        Assert.Equal("first", info.Name);
    }

    [Fact]
    public void TryAddDevice_BusySector_ReturnsSectorBusyAndDisposesDevice()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        Assert.Equal(IdState.Valid, manager.TryAddDevice(new FakePortController(), null, 0, out _));

        var rejected = new FakePortController();
        IdState state = manager.TryAddDevice(rejected, null, 0, out int id);

        Assert.Equal(IdState.SectorBusy, state);
        Assert.Equal(-2, id);
        Assert.Equal(1, rejected.DisposeCount);
        Assert.Equal(1, manager.Count);
    }

    [Fact]
    public void TryAddDevice_FullRegistry_ReturnsNotAssignedAndDisposesDevice()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        for (uint sector = 0; sector < manager.PortBus.SectorCount; sector++)
            Assert.Equal(IdState.Valid, manager.TryAddDevice(new FakePortController(), null, sector, out _));

        var rejected = new FakePortController();
        IdState state = manager.TryAddDevice(rejected, null, 0, out int id);

        Assert.Equal(IdState.NotAssigned, state);
        Assert.Equal(-1, id);
        Assert.Equal(1, rejected.DisposeCount);
    }

    [Fact]
    public void RemoveDevice_FreesSlotAndNextRegistrationReusesId()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        var first = new FakePortController();
        Assert.Equal(IdState.Valid, manager.TryAddDevice(first, "first", 0, out int firstId));
        Assert.Equal(IdState.Valid, manager.TryAddDevice(new FakePortController(), "second", 1, out int secondId));

        Assert.True(manager.RemoveDevice(firstId));

        Assert.Equal(1, manager.Count);
        Assert.Null(manager.GetDevice(firstId));
        Assert.Equal(1, first.DisposeCount);
        Assert.True(manager.PortBus.IsFreeSector(0));

        var replacement = new FakePortController();
        Assert.Equal(IdState.Valid, manager.TryAddDevice(replacement, "replacement", 0, out int reusedId));
        Assert.Equal(firstId, reusedId);
        Assert.NotEqual(secondId, reusedId);
        Assert.Same(replacement, manager.GetDevice(reusedId));
    }

    [Fact]
    public void RemoveDevice_UnknownId_ReturnsFalse()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);

        Assert.False(manager.RemoveDevice(-1));
        Assert.False(manager.RemoveDevice(100));
    }

    [Fact]
    public void ChangeSector_MovesDeviceBetweenSectors()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        var device = new FakePortController { ValueToRead = 0x33 };
        Assert.Equal(IdState.Valid, manager.TryAddDevice(device, null, 0, out int id));

        Assert.True(manager.ChangeSector(id, 3));

        Assert.True(manager.PortBus.IsFreeSector(0));
        Assert.False(manager.PortBus.IsFreeSector(3));
        Assert.Equal(BiosStatus.Success, manager.PortBus.ReadPort(3 * 8).Status);
        Assert.Equal(BiosStatus.NullDeviceInput, manager.PortBus.ReadPort(0).Status);
    }

    [Fact]
    public void ChangeSector_RejectsBusyOrOutOfRangeSector()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        Assert.Equal(IdState.Valid, manager.TryAddDevice(new FakePortController(), null, 0, out int firstId));
        Assert.Equal(IdState.Valid, manager.TryAddDevice(new FakePortController(), null, 1, out _));

        Assert.False(manager.ChangeSector(firstId, 1));
        Assert.False(manager.ChangeSector(firstId, manager.PortBus.SectorCount));
        Assert.False(manager.ChangeSector(100, 2));
    }

    [Fact]
    public void CreateDevice_IsNotRegistered()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);

        using var device = manager.CreateDevice(RamSize.B64, IProcessorPolicy.Default);

        Assert.Equal(RamSize.B64.Bytes, device.MaxRamSize);
        Assert.Equal(0, manager.Count);
        Assert.Empty(manager.GetAllDevices());
    }

    [Fact]
    public void Dispose_DisposesDevicesAndRejectsFurtherCalls()
    {
        var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        var device = new FakePortController();
        Assert.Equal(IdState.Valid, manager.TryAddDevice(device, null, 0, out _));

        manager.Dispose();
        manager.Dispose();

        Assert.Equal(1, device.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => manager.Count);
        Assert.Throws<ObjectDisposedException>(() => manager.GetAllDevices());
        Assert.Throws<ObjectDisposedException>(() => manager.PortBus);

        var late = new FakePortController();
        Assert.Throws<ObjectDisposedException>(() => manager.TryAddDevice(late, null, 0, out _));
        Assert.Equal(1, late.DisposeCount);
    }
}
