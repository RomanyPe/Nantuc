using Nantuc.Compiler.Asm.IR;
using Nantuc.Compiler.C.Optimizations;

namespace Nantuc.Hosting.Project;

/// <summary>
/// Оптимизаторы компилятора
/// </summary>
public sealed class CompilerOptimizer
{
    internal AstOptimizer AstOptimizer { get; }
    internal IROptimizer IROptimizer { get; }
    public CompilerIROptimizer CompilerIROptimizer { get; }
    public CompilerAstOptimizer CompilerAstOptimizer { get; }

    public CompilerOptimizer()
    {
        AstOptimizer = new();
        IROptimizer = new();
        CompilerAstOptimizer = new(AstOptimizer);
        CompilerIROptimizer = new(IROptimizer);
    }
}
