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
        if (HasCommand)
        {
            HasCommand = false;

            if (HasExternalCommand)
                ProcessExternalCommandsSlow();
            if (HasSimulationStatus)
                ProcessSimulationStatusSlow();
        }
    }
    
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ProcessExternalCommandsSlow()
    {
        HasExternalCommand = false;

        while (_externalCommands.TryDequeue(out uint cmd))
        {
            ExecuteExternalCommand(cmd);
            if (!IsRunning) break;
        }

        if (!_externalCommands.IsEmpty)
        {
            HasExternalCommand = true;
            HasCommand = true;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ProcessSimulationStatusSlow()
    {
        HasSimulationStatus = false;

        while (_statusFromSimulation.TryDequeue(out BiosStatus result))
        {
            if (result != BiosStatus.Success)
            {
                _faultData = new(result, _lastFaultData, _registers[RegType.rIP], 0);
                IsRunning = !IsTerminal(result) && _processorPolicy.ShouldContinue(_faultData);
                break;
            }
        }

        if (!_statusFromSimulation.IsEmpty)
        {
            HasSimulationStatus = true;
            HasCommand = true;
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