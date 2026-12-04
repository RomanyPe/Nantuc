using Nantuc.Compiler.Asm.Parser;
using Nantuc.Compiler.C.AST;

namespace Nantuc.Compiler.C.CodeGenerator.Statement;

public partial class StatementGenerator
{
    // ============================================================
    // Inline Asm
    // ============================================================
    private void GenerateInlineAsm(InlineAsmNode Asm)
        => new AssemblerParser().Assemble(Asm.AsmCode, _asm, allowDataSection: false);
}