using Nantuc.Common;

namespace Nantuc.Kernel.ProcessorSystem;

public sealed partial class Processor
{
    // ============================================================
    // Стек: PUSH / POP.
    // ============================================================

    private BiosStatus InstructionPUSH(RegType reg)
    {
        ulong value = _registers[reg.Int()];
        ulong sp = _registers[RegType.rSP.Int()];

        if (sp < 8) return RecordFaultContext(BiosStatus.SegmentationFault, sp);

        sp -= 8;

        if (_registers[RegType.rHP.Int()] >= sp)
            return RecordFaultContext(BiosStatus.SegmentationFault, sp);

        if (!_ram.TryWriteInt64LE(sp, value))
            return RecordFaultContext(_ram.UpdateAndReadStatus(), _ram.FaultData);

        _registers[RegType.rSP.Int()] = sp;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionPOP(RegType reg)
    {
        ulong sp = _registers[RegType.rSP.Int()];
        if (sp >= _stackBase)
            return RecordFaultContext(BiosStatus.StackUnderflow, _registers[RegType.rIP.Int()]);

         if (!_ram.TryReadInt64LE(sp, out var readResult))
            return RecordFaultContext(_ram.UpdateAndReadStatus(), _ram.FaultData);

        sp += 8;

        _registers[reg.Int()] = readResult;
        _registers[RegType.rSP.Int()] = sp;

        return BiosStatus.Success;
    }
}