using Nantuc.Compiler.Asm.Base;

namespace Nantuc.Compiler.Asm.IR;

public sealed class AsmData(
    byte[] data,
    int alignment = 8,
    IReadOnlyList<DataRelocation>? relocations = null) : AsmItem
{
    public byte[] Data { get; } = data;
    public int Alignment { get; set; } = alignment;
    public IReadOnlyList<DataRelocation>? Relocations { get; } = relocations;
}
