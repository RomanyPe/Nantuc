using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.PortBusSystem;
using Nantuc.Kernel.ProcessorSystem;
using Nantuc.Kernel.RamSystem;

namespace Nantuc.Kernel.DeviceSystem;

public sealed class DeviceCore : IDisposable
{

    private int _disposed = 0;

    public byte[] IoMemory { get; }
    public IProcessorPolicy ProcessorPolicy { get; }

    public Processor Processor { get; }
    public MemoryBus Ram { get; }

    public IReadOnlyNativeBuffer NativeReadOnlyBuffer => Ram.NativeReadOnlyBuffer;
    public bool IsRunning => Processor.IsRunning;
    public ulong MaxRamSize => Ram.Length;
    public bool IsDisposed => Interlocked.CompareExchange(ref _disposed, 0, 0) != 0;

    public DeviceCore(PortBus portBus, RamSize size, IProcessorPolicy processorFaultPolicy)
    {
        ProcessorPolicy = processorFaultPolicy;
        var ram = new MemoryBus(size);
        var processor = new Processor(ram, portBus, ProcessorPolicy);
        Processor = processor;
        Ram = ram;

        IoMemory = new byte[portBus.PortsOnDevice];
    }


    public byte ReadPort(ulong offset)
    {
        if (offset >= (ulong)IoMemory.Length)
            return 0;
        return IoMemory[offset];
    }

    public void WritePort(ulong offset, byte value)
    {
        if (offset < (ulong)IoMemory.Length)
            IoMemory[offset] = value;
    }

    public void WakeProcessor()
    {
        Processor.EnqueueExternalCommand((uint)OpCode.WAKE);
    }

    public void EnqueueExternalCommand(uint instruction)
    {
        ThrowIfDisposed();
        Processor.EnqueueExternalCommand(instruction);
    }

    public void Stop()
    {
        ThrowIfDisposed();
        Processor.EnqueueBiosStatus(BiosStatus.HostStopped);
    }

    public ProcessorFault GetLastFault()
    {
        ThrowIfDisposed();
        return Processor.GetDiagnosticData();
    }

    public void CopyRegisters(Span<ulong> destination)
    {
        ThrowIfDisposed();
        Processor.CopyRegisters(destination);
    }

    public void ClearRegisters()
    {
        ThrowIfDisposed();
        Processor.Reset();
    }

    public void LoadProgram(ReadOnlySpan<byte> program, ulong loadAddress)
    {
        ThrowIfDisposed();
        ThrowIfRunning();
        ulong ramLength = Ram.Length;
        ulong programLength = (ulong)program.Length;

        if (loadAddress > ramLength || programLength > ramLength - loadAddress)
            throw new InvalidOperationException(
                $"Failed to write the program to the address 0x{loadAddress:X}");

        Ram.WriteBytes(program, loadAddress);
        Processor.InitHeap(loadAddress, (ulong)program.Length);
    }

    /// <summary>
    /// Пытается загрузить программу в ОЗУ устройства.
    /// </summary>
    public bool TryLoadProgram(ReadOnlySpan<byte> program, ulong loadAddress)
    {
        ThrowIfDisposed();
        ulong ramLength = Ram.Length;
        ulong programLength = (ulong)program.Length;

        if (Processor.IsRunning || loadAddress > ramLength || programLength > ramLength - loadAddress)
            return false;

        Ram.WriteBytes(program, loadAddress);
        Processor.InitHeap(loadAddress, (ulong)program.Length);
        return true;
    }

    public void LoadData(ReadOnlySpan<byte> program, ulong startAddress, ulong length)
    {
        ThrowIfDisposed();
        ulong ramLength = Ram.Length;
        ulong programLength = (ulong)program.Length;

        if (programLength < length || startAddress > ramLength || programLength > ramLength - startAddress)
            throw new InvalidOperationException(
                $"Failed to write the program to the address 0x{startAddress:X}");

        Ram.WriteBytes(program, startAddress);
        Processor.InitHeap(startAddress, (ulong)program.Length);
    }

    public bool TryLoadData(ReadOnlySpan<byte> program, ulong startAddress, ulong length)
    {
        ThrowIfDisposed();
        ulong ramLength = Ram.Length;
        ulong programLength = (ulong)program.Length;

        if (programLength < length || startAddress > ramLength || programLength > ramLength - startAddress)
            return false;

        Ram.WriteBytes(program, startAddress);
        return true;
    }

    /// <summary>
    /// Очищает ОЗУ устройства.
    /// </summary>
    public void ResetMemoryRam()
    {
        ThrowIfDisposed();
        ThrowIfRunning();
        Ram.ClearMemory();
    }

    public void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(IsDisposed, this);
    public void ThrowIfRunning()
    {
        if (Processor.IsRunning)
            throw new InvalidOperationException("Processor is currently running.");
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        Processor.Abort();
        Ram.Dispose();
        GC.SuppressFinalize(this);
    }
}
