using Nantuc.Common;

namespace Nantuc.Hosting.Emulation;

/// <summary> 
/// Билдер для <see cref="Emulator"/>
/// Дефолтный <see cref="PortSize"/>: <see cref="PortSize.KB64"/>
/// Дефолтный <see cref="DevicePortSize"/>: <see cref="DevicePortSize.B16"/> 
/// </summary>
public class EmulatorBuilder
{
    private PortSize _portBusSize = PortSize.KB64;
    private DevicePortSize _portsPerDevice = DevicePortSize.B16;

    /// <summary>
    /// Сменить стандартный <see cref="PortSize"/>, дефолтный <see cref="PortSize.KB64"/>
    /// </summary>
    public EmulatorBuilder WithPortBusSize(PortSize ports)
    {
        _portBusSize = ports;
        return this;
    }

    /// <summary>
    /// Сменить стандартный <see cref="DevicePortSize"/>, дефолтный <see cref="DevicePortSize.B16"/>
    /// </summary
    public EmulatorBuilder WithPortsPerDevice(DevicePortSize portsOnDev)
    {
        _portsPerDevice = portsOnDev;
        return this;
    }
    /// <summary>
    /// Собрать <see cref="Emulator"/> из имеющихся данных
    /// </summary>
    public Emulator Build()
    {
        return new Emulator(new(_portBusSize, _portsPerDevice));
    }
}
