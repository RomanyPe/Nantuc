using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using Nantuc.Benchmarks.Core;
using System.Collections.Concurrent;

namespace Nantuc.Benchmarks.BenchmarkDotNet;

internal static class NantucStatsStore
{
    // StepsOnce на кейс (обновляется после каждого прогона, значение стабильно).
    public static readonly ConcurrentDictionary<string, long> StepsPerCase = new();
}

internal static class NantucStatsHelper
{
    public static string? ExtractCaseName(BenchmarkCase bc)
    {
        foreach (var p in bc.Parameters.Items)
        {
            if (p.Name != "Case") continue;
            if (p.Value is BenchCase bench) return bench.Name;
            var s = p.Value?.ToString();
            if (string.IsNullOrEmpty(s)) continue;
            var idx = s.IndexOf(',');
            return idx < 0 ? s : s[..idx];
        }
        return null;
    }

    public static double[] GetNsValues(BenchmarkReport report)
        => [.. report.GetResultRuns().Select(m => m.Nanoseconds)];

    /// <summary>StepsOnce * 1000 / ns — «мгновенная» MIPS-скорость на итерацию.</summary>
    public static double[] GetMipsValues(double[] ns, long steps)
        => [.. ns.Select(t => steps * 1000.0 / Math.Max(1e-9, t))];
}