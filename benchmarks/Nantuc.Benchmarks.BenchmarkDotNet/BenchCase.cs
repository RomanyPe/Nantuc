using Nantuc.VmApplication.Project;

namespace Nantuc.Benchmarks.BenchmarkDotNet;

public record BenchCase(
    string Name,
    string ProgramText,
    SourceLanguage Language = SourceLanguage.NantucC)
{
    public override string ToString() => $"{Name}, Lang: {Language}";
}