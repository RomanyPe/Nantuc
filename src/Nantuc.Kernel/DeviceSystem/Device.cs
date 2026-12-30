using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.PortBusSystem;
using Nantuc.Kernel.ProcessorSystem;

namespace Nantuc.Kernel.DeviceSystem;

/// <summary>
/// Вычислительное устройство: собственные ОЗУ и процессор, плюс блок портов ввода-вывода.
/// Реализует <see cref="IPortController"/>, поэтому может быть зарегистрировано на <see cref="PortBus"/>.
/// </summary>
/// <remarks>
/// <para>
/// Устройство не является потокобезопасным: одновременно выполнять <see cref="Run"/>,
/// <see cref="DebugRun"/> или пошаговые методы из разных потоков нельзя. <see cref="Stop"/>
/// и <see cref="WakeProcessor"/> можно вызывать из другого потока - они сигналят
/// внутренний <see cref="ManualResetEventSlim"/> и очередь команд процессора.
/// </para>
/// </remarks>
public sealed partial class Device : IPortController
{
    private readonly ManualResetEventSlim _wakeSignal = new(false);
    private readonly DeviceCore _core;
    private readonly Processor _processor;

    public Device(PortBus portBus, RamSize size, IProcessorPolicy processorFaultPolicy)
    {
        _core = new(portBus, size, processorFaultPolicy);
        _processor = _core.Processor;
    }

    public IReadOnlyNativeBuffer NativeReadOnlyBuffer => _core.NativeReadOnlyBuffer;
    public bool IsRunning => _core.IsRunning;
    public ulong MaxRamSize => _core.MaxRamSize;

    public long StepCount
    {
        get => Volatile.Read(ref field);
        private set => Volatile.Write(ref field, value);
    }

    public void Dispose()
    {
        if (_core.IsDisposed)
            return;
        _core.Dispose();
        _wakeSignal.Set();
        _wakeSignal.Dispose();
        GC.SuppressFinalize(this);
    }

    ~Device()
    {
        if (_core.IsDisposed)
            return;
        _core.Dispose();
        _wakeSignal.Set();
        _wakeSignal.Dispose();
    }
}