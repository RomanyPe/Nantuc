using Nantuc.Common;
using System.Runtime.CompilerServices;
using static Nantuc.Common.InstructionDecoder;

namespace Nantuc.Kernel.ProcessorSystem;

public sealed partial class Processor
{
    // ============================================================
    // Внешние команды и статусы BIOS из очередей.
    // ============================================================

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void CommandFetch()
    {
        if (Volatile.Read(ref _hasCommand))
        {
            Volatile.Write(ref _hasCommand, false);

            if (Volatile.Read(ref _hasExternalCommand))
                ProcessExternalCommandsSlow();
            if (Volatile.Read(ref _hasSimulationStatus))
                ProcessSimulationStatusSlow();
        }
    }
    
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ProcessExternalCommandsSlow()
    {
        Volatile.Write(ref _hasExternalCommand, false);

        while (_externalCommands.TryDequeue(out uint cmd))
        {
            ExecuteExternalCommand(cmd);
            if (!IsRunning) break;
        }

        if (!_externalCommands.IsEmpty)
        {
            Volatile.Write(ref _hasExternalCommand, true);
            Volatile.Write(ref _hasCommand, true);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ProcessSimulationStatusSlow()
    {
        Volatile.Write(ref _hasSimulationStatus, false);

        while (_statusFromSimulation.TryDequeue(out BiosStatus result))
        {
            if (result != BiosStatus.Success)
            {
                _faultData = new(result, _lastFaultData, _registers[RegType.rIP.Int()], 0);
                Volatile.Write(ref _isRunning, !IsTerminal(result) && _processorPolicy.ShouldContinue(_faultData));
                break;
            }
        }

        if (!_statusFromSimulation.IsEmpty)
        {
            Volatile.Write(ref _hasSimulationStatus, true);
            Volatile.Write(ref _hasCommand, true);
        }
    }

    private void ExecuteExternalCommand(uint rawInst)
    {
        OpCode opCode = GetOpCode(rawInst);
        switch (opCode)
        {
            case OpCode.END: _isRunning = false; return;
            case OpCode.HALT: _isSleeping = true; return;
            case OpCode.WAKE: _isSleeping = false; return;
            default: return;
        }
    }

}