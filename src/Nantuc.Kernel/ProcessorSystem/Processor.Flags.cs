using Nantuc.Common;

namespace Nantuc.Kernel.ProcessorSystem;

public sealed partial class Processor
{
    // ============================================================
    // Флаги: CMP/TEST, предикаты Zero/Negative, SetFlags.
    // ============================================================

    private bool ZeroFlagSet => GetZeroFlagSet(_registers[RegType.rFL]);
    private bool NegativeFlagSet => GetNegativeFlagSet(_registers[RegType.rFL]);
    private bool CarryFlagSet => GetCarryFlagSet(_registers[RegType.rFL]);
    private bool OverflowFlagSet => GetOverflowFlagSet(_registers[RegType.rFL]);

    private static bool GetZeroFlagSet(ulong value) => (value & 1UL) != 0UL;
    private static bool GetNegativeFlagSet(ulong value) => (value & 2UL) != 0UL;
    private static bool GetCarryFlagSet(ulong value) => (value & 4UL) != 0UL;
    private static bool GetOverflowFlagSet(ulong value) => (value & 8UL) != 0UL;

    private void SetFlags(ulong res, ulong carryFlag = 0UL, ulong overflowFlag = 0UL)
    {
        ulong zeroFlag = (res == 0) ? 1UL : 0UL;
        ulong negativeFlag = res >> 63;

        // Формируем регистр флагов: 
        // бит 0 = Zero, бит 1 = Negative, бит 2 = Carry, бит 3 = Overflow
        _registers[RegType.rFL] = zeroFlag
                                      | (negativeFlag << 1)
                                      | (carryFlag << 2)
                                      | (overflowFlag << 3);
    }

    private BiosStatus InstructionCMP(RegType r1, RegType r2)
    {
        ulong v1 = _registers[r1];
        ulong v2 = _registers[r2];
        ulong res = v1 - v2;

        ulong carryFlag = (v1 < v2) ? 1UL : 0UL;
        ulong overflowFlag = ((v1 ^ v2) & (v1 ^ res)) >> 63;

        SetFlags(res, carryFlag, overflowFlag);
        return BiosStatus.Success;
    }

    private BiosStatus InstructionTEST(RegType r1, RegType r2)
    {
        ulong res = _registers[r1] & _registers[r2];

        SetFlags(res, 0UL, 0UL);
        return BiosStatus.Success;
    }
}