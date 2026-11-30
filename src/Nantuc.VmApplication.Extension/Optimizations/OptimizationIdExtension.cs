using Nantuc.Contracts;

namespace Nantuc.VmApplication.Extensions.Optimizations;

public static class OptimizationIdExtension
{
    extension(OptimizationId id)
    {
        public OptimizationId WithIRPrefix()
        {
            return new OptimizationId($"ir.{id.Value}");
        }
        public OptimizationId WithRule()
        {
            return new OptimizationId($"{id.Value}-rule");
        }
        public OptimizationId WithASTNodePrefix()
        {
            return new OptimizationId($"astnode-opt.{id.Value}");
        }
    }
}
