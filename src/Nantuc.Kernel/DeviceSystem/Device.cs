using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.PortBusSystem;
using Nantuc.Kernel.ProcessorSystem;
using Nantuc.Kernel.RamSystem;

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
    private sealed class DeviceScope(Processor processor, MemoryBus memoryBus) : IDisposable
    {
        private Processor? _processor = processor;
        private MemoryBus? _ram = memoryBus;
        private ManualResetEventSlim? _wakeSignal = new(false);

        public Processor Processor => _processor!;
        public MemoryBus Ram => _ram!;
        public ManualResetEventSlim WakeSignal => _wakeSignal!;

        public void Dispose()
        {
            var processor = Interlocked.Exchange(ref _processor, null);
            processor?.EnqueueBiosStatus(BiosStatus.HostStopped);

            var wakeSignal = Interlocked.Exchange(ref _wakeSignal, null);
            if (wakeSignal is not null)
            {
                wakeSignal.Set();
                wakeSignal.Dispose();
            }

            var ram = Interlocked.Exchange(ref _ram, null);
            ram?.Dispose();
        }
    }

    private readonly byte[] _ioMemory;
    private readonly DeviceScope _scope;
    private readonly IProcessorPolicy _processorPolicy;
    private long _stepCounter = 0;
    private int _disposed = 0;

    public IReadOnlyNativeBuffer NativeReadOnlyBuffer => _scope.Ram.NativeReadOnlyBuffer;
    public bool IsRunning => _scope.Processor.IsRunning;
    public ulong MaxRamSize => _scope.Ram.Length;
    public long StepCount => Volatile.Read(ref _stepCounter);

    public Device(PortBus portBus, RamSize size, IProcessorPolicy processorFaultPolicy)
    {
        _processorPolicy = processorFaultPolicy;
        var ram = new MemoryBus(size);
        var processor = new Processor(ram, portBus, _processorPolicy);
        _scope = new DeviceScope(processor, ram);
        _ioMemory = new byte[portBus.PortsOnDevice];
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        _scope.Dispose();
        GC.SuppressFinalize(this);
    }

    ~Device()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        // Конструктор мог не дойти до создания _scope (например, OOM при выделении ОЗУ).
        _scope?.Dispose();
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
    }
}