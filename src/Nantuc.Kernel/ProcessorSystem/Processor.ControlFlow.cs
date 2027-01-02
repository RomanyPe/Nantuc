using Nantuc.Common;

namespace Nantuc.Kernel.ProcessorSystem;

public sealed partial class Processor
{
    // ============================================================
    // Управление потоком: переходы, CALL/RET, END/HALT.
    // ============================================================

    private BiosStatus InstructionJMP()
    {
        BiosStatus status = Get64IntData(out var t);
        if (status != BiosStatus.Success) return status;

        if (t >= _ram.Length)
            return RecordFaultContext(BiosStatus.SegmentationFault, t);

        _registers[RegType.rIP] = t;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionJZ()
    {
        BiosStatus status = Get64IntData(out var t);
        if (status != BiosStatus.Success) return status;

        if (t >= _ram.Length)
            return RecordFaultContext(BiosStatus.SegmentationFault, t);

        if (ZeroFlagSet) _registers[RegType.rIP] = t;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionJNZ()
    {
        BiosStatus status = Get64IntData(out var t);
        if (status != BiosStatus.Success) return status;

        if (t >= _ram.Length)
            return RecordFaultContext(BiosStatus.SegmentationFault, t);

        if (!ZeroFlagSet) _registers[RegType.rIP] = t;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionJL()
    {
        BiosStatus status = Get64IntData(out var t);
        if (status != BiosStatus.Success) return status;

        if (t >= _ram.Length)
            return RecordFaultContext(BiosStatus.SegmentationFault, t);

        // JL: SF != OF
        var f = _registers[RegType.rFL];
        if (GetNegativeFlagSet(f) != GetOverflowFlagSet(f)) _registers[RegType.rIP] = t;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionJG()
    {
        BiosStatus status = Get64IntData(out var t);
        if (status != BiosStatus.Success) return status;

        if (t >= _ram.Length)
            return RecordFaultContext(BiosStatus.SegmentationFault, t);

        // Использование битового & здесь нужно для производительности:
        // - отсутсвие короткого пути из за которого происходят проблемы с предсказателем перехода
        // - вычисление обоих флагов очень легкая операция и короткий путь здесь не сильно влияет
        // JG: !ZF & (SF == OF)
        var f = _registers[RegType.rFL];
        if (!GetZeroFlagSet(f) & (GetNegativeFlagSet(f) == GetOverflowFlagSet(f)))
            _registers[RegType.rIP] = t;
        return BiosStatus.Success;
    }
    private BiosStatus InstructionJB()
    {
        BiosStatus status = Get64IntData(out var t);
        if (status != BiosStatus.Success) return status;

        if (t >= _ram.Length)
            return RecordFaultContext(BiosStatus.SegmentationFault, t);

        if (CarryFlagSet) _registers[RegType.rIP] = t;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionJA()
    {
        BiosStatus status = Get64IntData(out var t);
        if (status != BiosStatus.Success) return status;

        if (t >= _ram.Length)
            return RecordFaultContext(BiosStatus.SegmentationFault, t);

        // Использование битового & здесь нужно для производительности:
        // - отсутсвие короткого пути из за которого происходят проблемы с предсказателем перехода
        // - вычисление обоих флагов очень легкая операция и короткий путь здесь не сильно влияет

        // эквевалент !CarryFlagSet & !ZeroFlagSet
        var f = _registers[RegType.rFL];
        if (!GetCarryFlagSet(f) & !GetZeroFlagSet(f)) _registers[RegType.rIP] = t;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionJMP_IND(RegType r)
    {
        var nextIp = _registers[r];
        if (nextIp >= _ram.Length)
            return RecordFaultContext(BiosStatus.SegmentationFault, nextIp);

        _registers[RegType.rIP] = nextIp;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionCALL_IND(RegType r)
    {
        var nextIp = _registers[r];
        return InstructionBodyCALL(nextIp);
    }

    private BiosStatus InstructionCALL()
    {
        BiosStatus status = Get64IntData(out var t);
        if (status != BiosStatus.Success) return status;
        return InstructionBodyCALL(t);
    }

    private BiosStatus InstructionBodyCALL(ulong targetAddress)
    {
        if (targetAddress >= _ram.Length)
            return RecordFaultContext(BiosStatus.SegmentationFault, targetAddress);

        ulong oldSp = _registers[RegType.rSP];

        if (oldSp < 8)
            return RecordFaultContext(BiosStatus.SegmentationFault, oldSp);

        ulong sp = oldSp - 8;

        if (_registers[RegType.rHP] >= sp)
            return RecordFaultContext(BiosStatus.SegmentationFault, sp);

        if(!_ram.TryWriteInt64LE(sp, _registers[RegType.rIP]))
            return RecordFaultContext(_ram.UpdateAndReadStatus(), _ram.FaultData);

        _registers[RegType.rSP] = sp;
        _registers[RegType.rIP] = targetAddress;

        return BiosStatus.Success;
    }

    private BiosStatus InstructionRET()
    {
        ulong sp = _registers[RegType.rSP];

        if (sp >= _stackBase)
            return RecordFaultContext(BiosStatus.StackUnderflow, _registers[RegType.rIP]);
        if (!_ram.TryReadInt64LE(sp, out var returnAddress))
            return RecordFaultContext(_ram.UpdateAndReadStatus(), _ram.FaultData);
        if (returnAddress >= _ram.Length)
            return RecordFaultContext(BiosStatus.SegmentationFault, returnAddress);

        _registers[RegType.rSP] = sp + 8;
        _registers[RegType.rIP] = returnAddress;

        return BiosStatus.Success;
    }

    private BiosStatus EndProgram()
    {
        _isRunning = false;
        return BiosStatus.EndProgram;
    }

    private BiosStatus InstructionABORT()
    {
        BiosStatus status = Get64IntData(out var data);
        if (status != BiosStatus.Success) return status;

        return (BiosStatus)data;
    }

    private BiosStatus InstructionHALT()
    {
        _isSleeping = true;
        _hasCommand = true;
        return BiosStatus.Success;
    }
}
