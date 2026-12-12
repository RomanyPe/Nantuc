using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.PortBusSystem;
using Nantuc.Kernel.RamSystem;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace Nantuc.Kernel.ProcessorSystem;

/// <summary>
/// Процессор виртуальной машины Nantuc: исполняет инструкции <see cref="OpCode"/>,
/// взаимодействует с ОЗУ через <see cref="MemoryBus"/> и с устройствами через <see cref="PortBus"/>.
/// </summary>
/// <remarks>
/// <para>
/// Состояние: 32 регистра по 64 бита (см. <see cref="RegType"/>), флаги в <see cref="RegType.rFL"/>,
/// очереди внешних команд и статусов BIOS. Основной цикл исполнения - <see cref="Step"/>.
/// </para>
/// <para>
/// <see cref="Step"/> и метод <see cref="LaunchProgramm"/> не являются потокобезопасными
/// относительно друг друга; <see cref="EnqueueExternalCommand"/> и <see cref="EnqueueBiosStatus"/>
/// можно вызывать из другого потока - они используют lock-free очередь и <c>Volatile</c>-запись флагов.
/// </para>
/// </remarks>
/// <param name="ram">Шина ОЗУ.</param>
/// <param name="portBus">Шина портов ввода-вывода.</param>
/// <param name="processorPolicy">Политика, определяющая, продолжать ли исполнение после сбоя.</param>
public sealed partial class Processor(MemoryBus ram, PortBus portBus, IProcessorPolicy processorPolicy)
{
    private unsafe struct ArrayRegisters
    { 
        public fixed ulong _data[RegTypeExtension.CountInt];
        
        public ulong this[RegType i]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _data[i.Int];
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => _data[i.Int] = value;
        }
    }

    private ArrayRegisters _registers;

    private readonly ConcurrentQueue<uint> _externalCommands = new();
    private readonly ConcurrentQueue<BiosStatus> _statusFromSimulation = [];
    private readonly IProcessorPolicy _processorPolicy = processorPolicy;
    private readonly MemoryBus _ram = ram;
    private readonly PortBus _portBus = portBus;

    private ulong _stackBase;
    private bool _aborted = false;
    private bool _isRunning = false;
    private bool _hasSimulationStatus = false;
    private bool _hasExternalCommand = false;
    private bool _isSleeping = false;
    private bool _hasCommand = false;
    private ulong _lastFaultData;

    private static ProcessorFault NullFaultData => new(BiosStatus.Success, 0, 0, OpCode.NOP);
    private ProcessorFault _faultData = NullFaultData;

    public bool IsAborted => Volatile.Read(ref _aborted);
    public bool IsSleeping => Volatile.Read(ref _isSleeping);
    public bool IsRunning => Volatile.Read(ref _isRunning);

    public void InitHeap(ulong loadAddress, ulong length)
    {
        ulong programEnd = loadAddress + length;
        ulong heapStart = programEnd.AlignUp(8UL);
        InitRegHP(heapStart);
    }

    public ProcessorFault GetDiagnosticData() => _faultData;

    public void EnqueueBiosStatus(BiosStatus status)
    {
        _statusFromSimulation.Enqueue(status);
        Volatile.Write(ref _hasSimulationStatus, true);
        Volatile.Write(ref _hasCommand, true);
    }

    public void EnqueueExternalCommand(uint instruction)
    {
        _externalCommands.Enqueue(instruction);
        Volatile.Write(ref _hasExternalCommand, true);
        Volatile.Write(ref _hasCommand, true);
    }

    public void CopyRegisters(Span<ulong> destination)
    {
        if (destination.Length < RegTypeExtension.CountInt)
            throw new ArgumentException($"At least {RegTypeExtension.CountInt} elements are required", nameof(destination));
        for (int i = 0; i < RegTypeExtension.CountInt; i++)
            destination[i] = _registers[(RegType)i];
    }

    public void LaunchProgramm(ulong startAddress)
    {
        if (IsAborted)
            return;
        _faultData = NullFaultData;
        _isSleeping = false;
        _registers[RegType.rIP] = startAddress;
        _isRunning = true;
        _registers[RegType.rFL] = 0;

        ulong stackTop = _ram.Length.AlignDown(8UL);
        _stackBase = stackTop;
        _registers[RegType.rSP] = stackTop;
    }

    public void Reset()
    {
        if (IsAborted)
            return;
        _stackBase = 0;
        _faultData = NullFaultData;
        _lastFaultData = 0;
        _isRunning = false;
        _isSleeping = false;
        ClearRegs();
        while (_externalCommands.TryDequeue(out _)) ;
        while (_statusFromSimulation.TryDequeue(out _)) ;
        _hasCommand = false;
        _hasExternalCommand = false;
        _hasSimulationStatus = false;
    }

    public void InitRegHP(ulong hpInit) => _registers[RegType.rHP] = hpInit;

    private void ClearRegs()
    {
        for (RegType i = 0; i <= RegTypeExtension.LastValue; i++) _registers[i] = 0UL;
    }

    public void Abort()
    {
        Volatile.Write(ref _aborted, true);
    }
}