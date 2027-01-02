using Nantuc.Common;
using Nantuc.Compiler.Asm.IR;
using Nantuc.Compiler.C.Optimizations;
using Nantuc.Contracts;
using System.Text;

namespace Nantuc.Hosting.Extensions.Optimizations;

public class IRLog(OptimizationId id) : IRogOptimization
{
    private readonly List<OptimizationLogEntry> _entries = [];

    public OptimizationId Id => id;


    public void Append(int passCount, AsmItem item)
    {
        Append(passCount,FormatAsmItem(item));
    }
    
    private static string FormatAsmItem(AsmItem item)
        => item switch
        {
            AsmLabel label => $"{label.Name}:",
            AsmInstruction inst => FormatInstruction(inst),
            _ => "???",
        };

    private static string FormatInstruction(AsmInstruction inst)
    {
        var sb = new StringBuilder();
        sb.Append(inst.OpCode.AsText);

        // Суффикс размера для инструкций работы с памятью
        if (IsMemoryAccessOpCode(inst.OpCode))
            sb.Append('.').Append(inst.Size.AsText);

        sb.Append(' ');

        return GetOperandKind(inst.OpCode) switch
        {
            OperandKind.None => sb.ToString().TrimEnd(),
            OperandKind.OneRegister => sb.Append(inst.FirstReg.AsText).ToString(),
            OperandKind.TwoRegisters => sb.Append(inst.FirstReg.AsText).Append(", ")
                .Append(inst.SecondReg.AsText).ToString(),
            OperandKind.RegisterAndImmediate => FormatRegisterAndImmediate(sb, inst),
            OperandKind.JumpTarget => FormatJumpTarget(sb, inst),
            OperandKind.Immediate => FormatImmediate(sb, inst),
            _ => "???",
        };
    }

    private static bool IsMemoryAccessOpCode(OpCode opCode) => opCode switch
    {
        OpCode.LOAD or OpCode.STORE or OpCode.LOAD_IND or OpCode.STORE_IND => true,

        OpCode.STORE_UNSAFE or OpCode.STORE_IND_UNSAFE
            or OpCode.LOAD_UNSAFE or OpCode.LOAD_IND_UNSAFE => true,
        _ => false,
    };

    private static OperandKind GetOperandKind(OpCode opCode) => opCode switch
    {
        // Без операндов
        OpCode.NOP or OpCode.END or OpCode.RET or OpCode.HALT or OpCode.WAKE or OpCode.JMP_IND
            => OperandKind.None,

        OpCode.INC or OpCode.DEC or OpCode.NOT or OpCode.PUSH or OpCode.POP
            or OpCode.WAKE_INT or OpCode.CALL_IND
            => OperandKind.OneRegister,

        // Два регистра (обычные и с размером)
        OpCode.CMP or OpCode.TEST or OpCode.MOD or OpCode.SHL or OpCode.MOV
            or OpCode.ADD or OpCode.SUB or OpCode.AND or OpCode.OR or OpCode.XOR
            or OpCode.IN or OpCode.OUT or OpCode.SHR or OpCode.DIV or OpCode.MULT_INT
            or OpCode.LOAD_IND or OpCode.STORE_IND or OpCode.PROBE
            => OperandKind.TwoRegisters,

        OpCode.STORE_IND_UNSAFE or OpCode.LOAD_IND_UNSAFE => OperandKind.TwoRegisters,

        // LDI: регистр, immediate/метка; LOAD/STORE: регистр, адрес (immediate/метка)
        OpCode.LDI or OpCode.LOAD or OpCode.STORE
            => OperandKind.RegisterAndImmediate,
        OpCode.LOAD_UNSAFE or OpCode.STORE_UNSAFE => OperandKind.RegisterAndImmediate,
        OpCode.ABORT => OperandKind.Immediate,

        // Переходы и вызовы
        OpCode.JMP or OpCode.JZ or OpCode.JNZ or OpCode.JG or OpCode.JL or OpCode.CALL
            => OperandKind.JumpTarget,

        _ => OperandKind.Unknown,
    };

    private static string FormatRegisterAndImmediate(StringBuilder sb, AsmInstruction inst)
    {
        sb.Append(inst.FirstReg.AsText).Append(", ");
        AppendImmediateOrLabel(sb, inst);
        return sb.ToString();
    }

    private static string FormatJumpTarget(StringBuilder sb, AsmInstruction inst)
    {
        if (inst.TargetLabel != null)
            return sb.Append(inst.TargetLabel).ToString();
        if (inst.Immediate.HasValue)
            return sb.Append("0x").Append(inst.Immediate.Value.ToString("X")).ToString();
        return sb.Append("???").ToString();
    }

    private static string FormatImmediate(StringBuilder sb, AsmInstruction inst)
        => inst.Immediate.HasValue
            ? sb.Append("0x").Append(inst.Immediate.Value.ToString("X")).ToString()
            : sb.Append("???").ToString();

    private enum OperandKind
    {
        Unknown,
        None,
        OneRegister,
        TwoRegisters,
        RegisterAndImmediate,
        JumpTarget,
        Immediate,
    }

    private static void AppendImmediateOrLabel(StringBuilder sb, AsmInstruction inst)
    {
        if (inst.TargetLabel != null)
            sb.Append(inst.TargetLabel);
        else if (inst.Immediate.HasValue)
            sb.Append("0x").Append(inst.Immediate.Value.ToString("X"));
        else
            sb.Append("???");
    }

    public void Clear() => _entries.Clear();

    public void Append(int pass, string message) =>
        _entries.Add(new OptimizationLogEntry(pass, message));

    public IReadOnlyList<OptimizationLogEntry> GetLogs() => _entries;
}
