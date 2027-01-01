using Nantuc.Contracts;

namespace Nantuc.Compiler.C.Optimizations;

public class OptimizationResult(OptimizationId type) : IRogOptimization
{
    private readonly List<OptimizationLogEntry> _entries = [];
    public OptimizationId Id { get; } = type;

    public void Append(int pass, string message) =>
            _entries.Add(new OptimizationLogEntry(pass, message));
    public void Clear() => _entries.Clear();

    public IReadOnlyList<OptimizationLogEntry> GetLogs() => _entries;
}
