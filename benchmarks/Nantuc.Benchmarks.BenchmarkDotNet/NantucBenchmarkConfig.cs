using BenchmarkDotNet.Configs;

namespace Nantuc.Benchmarks.BenchmarkDotNet;

public sealed class NantucBenchmarkConfig : ManualConfig
{
    public NantucBenchmarkConfig()
    {
        AddColumnProvider(new NantucColumnProvider());
        AddExporter(new NantucStatsExporter());
    }
}