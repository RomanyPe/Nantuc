using Nantuc.Compiler.Asm.IR;
using Nantuc.Compiler.C.Optimizations;
using Nantuc.Hosting.Project;

namespace Nantuc.Hosting.Unsafe;

public static class CompilerOptimizerExtension
{
    extension(CompilerOptimizer opt)
    {
        public IROptimizer RawIROptimizer => opt.IROptimizer;

        public AstOptimizer RawAstOptimizer => opt.AstOptimizer;
    }
}