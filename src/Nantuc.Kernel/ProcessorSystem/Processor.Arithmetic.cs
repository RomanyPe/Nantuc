using Nantuc.Common;

namespace Nantuc.Kernel.ProcessorSystem;

public sealed partial class Processor
{
    // ============================================================
    // Арифметика и логика.
    // ============================================================

    private BiosStatus InstructionCASTZ(RegType reg, OpCodeSize size)
    {
        _registers[reg] = _registers[reg] & InstructionHelpers.MaskOf(size);
        return BiosStatus.Success;
    }

    private BiosStatus InstructionCASTS(RegType reg, OpCodeSize size)
    {
        _registers[reg] = InstructionHelpers.SignExtend(_registers[reg], size);
        return BiosStatus.Success;
    }

    private BiosStatus InstructionMOV(RegType reg1, RegType reg2)
    {
        _registers[reg1] = _registers[reg2];
        return BiosStatus.Success;
    }

    private BiosStatus InstructionLDI(RegType reg)
    {
        BiosStatus status = Get64IntData(out var data);
        if (status != BiosStatus.Success) return status;

        _registers[reg] = data;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionADD(RegType reg1, RegType reg2)
    {
        ulong value1 = _registers[reg1];
        ulong value2 = _registers[reg2];
        ulong res = value1 + value2;
        _registers[reg1] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionSUB(RegType reg1, RegType reg2)
    {
        ulong value1 = _registers[reg1];
        ulong value2 = _registers[reg2];
        ulong res = value1 - value2;
        _registers[reg1] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionINC(RegType reg)
    {
        ulong value1 = _registers[reg];
        ulong res = value1 + 1;
        _registers[reg] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionDEC(RegType reg)
    {
        ulong value1 = _registers[reg];
        ulong res = value1 - 1;
        _registers[reg] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionMULT_INT(RegType reg1, RegType reg2)
    {
        ulong regv1 = _registers[reg1];
        ulong regv2 = _registers[reg2];
        ulong res = regv1 * regv2;
        _registers[reg1] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionSHR(RegType reg1, RegType reg2)
    {
        ulong regv1 = _registers[reg1];
        byte regv2 = (byte)_registers[reg2];
        ulong res = regv1 >> regv2;
        _registers[reg1] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionSHL(RegType reg1, RegType reg2)
    {
        ulong regv1 = _registers[reg1];
        byte regv2 = (byte)_registers[reg2];
        ulong res = regv1 << regv2;
        _registers[reg1] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionDIV(RegType reg1, RegType reg2)
    {
        ulong divisor = _registers[reg2];
        if (divisor == 0)
            return RecordFaultContext(BiosStatus.DivOnZero, _registers[RegType.rIP]);

        ulong dividend = _registers[reg1];
        ulong res = dividend / divisor;
        _registers[reg1] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionMOD(RegType reg1, RegType reg2)
    {
        ulong divisor = _registers[reg2];
        if (divisor == 0)
            return RecordFaultContext(BiosStatus.DivOnZero, _registers[RegType.rIP]);

        ulong dividend = _registers[reg1];
        ulong res = dividend % divisor;
        _registers[reg1] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionAND(RegType reg1, RegType reg2)
    {
        ulong value1 = _registers[reg1];
        ulong value2 = _registers[reg2];
        ulong res = value1 & value2;
        _registers[reg1] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionOR(RegType reg1, RegType reg2)
    {
        ulong value1 = _registers[reg1];
        ulong value2 = _registers[reg2];
        ulong res = value1 | value2;
        _registers[reg1] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionXOR(RegType reg1, RegType reg2)
    {
        ulong value1 = _registers[reg1];
        ulong value2 = _registers[reg2];
        ulong res = value1 ^ value2;
        _registers[reg1] = res;
        return BiosStatus.Success;
    }

    private BiosStatus InstructionNOT(RegType reg)
    {
        ulong value = _registers[reg];
        ulong res = ~value;
        _registers[reg] = res;
        return BiosStatus.Success;
    }
}