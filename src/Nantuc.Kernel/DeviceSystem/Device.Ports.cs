using Nantuc.Common;

namespace Nantuc.Kernel.DeviceSystem;

public partial class Device
{
    /// <summary>
    /// Читает байт из блока портов устройства.
    /// </summary>
    public byte ReadPort(ulong offset)
    {
        if (offset >= (ulong)_ioMemory.Length)
            return 0;
        return _ioMemory[offset];
    }

    /// <summary>
    /// Записывает байт в блок портов устройства (вне диапазона - игнорируется).
    /// </summary>
    public void WritePort(ulong offset, byte value)
    {
        if (offset < (ulong)_ioMemory.Length)
            _ioMemory[offset] = value;
    }

    /// <summary>
    /// Будит процессор: ставит в очередь <see cref="OpCode.WAKE"/> и сигналит ожидание.
    /// </summary>
    /// <remarks>Безопасно вызывать из другого потока.</remarks>
    public void WakeProcessor()
    {
        _scope.Processor.EnqueueExternalCommand((uint)OpCode.WAKE);
        _scope.WakeSignal.Set();
    }

    /// <summary>
    /// Ставит в очередь процессора внешнюю команду и будит его.
    /// </summary>
    /// <remarks>Безопасно вызывать из другого потока.</remarks>
    public void EnqueueExternalCommand(uint instruction)
    {
        _scope.Processor.EnqueueExternalCommand(instruction);
        _scope.WakeSignal.Set();
    }
}