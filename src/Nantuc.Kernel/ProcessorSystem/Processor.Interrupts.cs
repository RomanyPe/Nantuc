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
        if (_hasCommand)
        {
            _hasCommand = false;

            if (_hasExternalCommand)
                ProcessExternalCommandsSlow();
            if (_hasSimulationStatus)
                ProcessSimulationStatusSlow();
        }
    }
    
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ProcessExternalCommandsSlow()
    {
        _hasExternalCommand = false;

        while (_externalCommands.TryDequeue(out uint cmd))
        {
            ExecuteExternalCommand(cmd);
            if (!IsRunning) break;
        }

        if (!_externalCommands.IsEmpty)
        {
            _hasExternalCommand = true;
            _hasCommand = true;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ProcessSimulationStatusSlow()
    {
        _hasSimulationStatus = false;

        while (_statusFromSimulation.TryDequeue(out BiosStatus result))
        {
            if (result != BiosStatus.Success)
            {
                _faultData = new(result, _lastFaultData, _registers[RegType.rIP], 0);
                _isRunning = !IsTerminal(result) && _processorPolicy.ShouldContinue(_faultData);
                break;
            }
        }

        if (!_statusFromSimulation.IsEmpty)
        {
            _hasSimulationStatus = true;
            _hasCommand = true;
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