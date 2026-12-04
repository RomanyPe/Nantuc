namespace Nantuc.Compiler.Asm.IR;

public sealed class AsmLabel(string name) : AsmItem
{
    public string Name { get; } = name;
}

