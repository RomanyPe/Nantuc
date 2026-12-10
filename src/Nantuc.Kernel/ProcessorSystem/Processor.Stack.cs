using Nantuc.Common;

namespace Nantuc.Kernel.ProcessorSystem;

public sealed partial class Processor
{
    // ============================================================
    // Стек: PUSH / POP.
    // ============================================================

    private BiosStatus InstructionPUSH(RegType reg)
    {
        ulong value = _registers[reg];
        ulong sp = _registers[RegType.rSP];

        if (sp < 8) return RecordFaultContext(BiosStatus.SegmentationFault, sp);

        sp -= 8;

        if (_registers[RegType.rHP] >= sp)
            return RecordFaultContext(BiosStatus.SegmentationFault, sp);

        if (!_ram.TryWriteInt64LE(sp, value))
            return RecordFaultContext(_ram.UpdateAndReadStatus(), _ram.FaultData);

        _registers[RegType.rSP] = sp;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionPOP(RegType reg)
    {
        ulong sp = _registers[RegType.rSP];
        if (sp >= _stackBase)
            return RecordFaultContext(BiosStatus.StackUnderflow, _registers[RegType.rIP]);

         if (!_ram.TryReadInt64LE(sp, out var readResult))
            return RecordFaultContext(_ram.UpdateAndReadStatus(), _ram.FaultData);

        sp += 8;

        _registers[reg] = readResult;
        _registers[RegType.rSP] = sp;

        return BiosStatus.Success;
    }
}