using Nantuc.Common;

namespace Nantuc.Compiler.Asm.IR;
public sealed class AsmInstruction(uint rawInstruction) : AsmItem
{
    public OpCode OpCode { get; } = InstructionDecoder.GetOpCode(rawInstruction);
    public OpCodeSize Size { get; } = InstructionDecoder.GetDataSizeCode(rawInstruction);
    public RegType FirstReg { get; } = InstructionDecoder.GetReg1(rawInstruction);
    public RegType SecondReg { get; } = InstructionDecoder.GetReg2(rawInstruction);

    public ulong? Immediate { get; } = null;

    public string? TargetLabel { get; } = null;

    public AsmInstruction(uint rawInstruction, ulong immediate)
        : this(rawInstruction)
    {
        Immediate = immediate;
    }

    public AsmInstruction(uint rawInstruction, string targetLabel)
        : this(rawInstruction)
    {
        TargetLabel = targetLabel;
    }

    public bool HasImmediate => Immediate.HasValue;
    public bool IsJump => TargetLabel != null;

    /// <summary>Байтовый размер инструкции в образе (с учётом padding и 64-битного операнда).</summary>
    public int ByteLength => HasImmediate || IsJump ? 4 + PaddingLength(4) + 8 : 4;

    private static int PaddingLength(int offset)
    {
        int aligned = (offset + 7) & ~7;
        return aligned - offset;
    }
}
