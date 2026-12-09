using Nantuc.VmApplication.Project;

namespace Nantuc.Benchmarks.Core;

public record BenchCase(
    string Name,
    string ProgramText,
    int Runs,
    int WarmupRuns,
    SourceLanguage Language = SourceLanguage.NantucC,
    long? ExpectedInstructions = null);