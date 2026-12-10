using Nantuc.Common;

namespace Nantuc.Kernel.DeviceSystem;

public partial class Device
{
    /// <summary>
    /// Читает байт из блока портов устройства.
    /// </summary>
    public byte ReadPort(ulong offset)
        => _core.ReadPort(offset);

    /// <summary>
    /// Записывает байт в блок портов устройства (вне диапазона - игнорируется).
    /// </summary>
    public void WritePort(ulong offset, byte value)
        => _core.WritePort(offset, value);
    
    /// <summary>
    /// Будит процессор: ставит в очередь <see cref="OpCode.WAKE"/> и сигналит ожидание.
    /// </summary>
    /// <remarks>Безопасно вызывать из другого потока.</remarks>
    public void WakeProcessor()
    {
        _core.WakeProcessor();
        _wakeSignal.Set();
    }

    /// <summary>
    /// Ставит в очередь процессора внешнюю команду и будит его.
    /// </summary>
    /// <remarks>Безопасно вызывать из другого потока.</remarks>
    public void EnqueueExternalCommand(uint instruction)
    {
        _core.EnqueueExternalCommand(instruction);
        _wakeSignal.Set();
    }
}