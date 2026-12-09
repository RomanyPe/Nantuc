using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using System;
using System.Collections.Concurrent;
using System.Linq;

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

    public static double Median(double[] sorted)
    {
        if (sorted.Length == 0) return 0;
        int n = sorted.Length;
        if (n % 2 == 1) return sorted[n / 2];
        return (sorted[n / 2 - 1] + sorted[n / 2]) / 2.0;
    }

    public static double TrimmedMean(double[] sorted, double trimPercent)
    {
        if (sorted.Length == 0) return 0;
        int cut = (int)Math.Floor(sorted.Length * trimPercent / 100.0);
        int start = cut, end = sorted.Length - cut;
        if (end <= start) return sorted[sorted.Length / 2];
        double sum = 0;
        for (int i = start; i < end; i++) sum += sorted[i];
        return sum / (end - start);
    }

    public static double StdDev(double[] values)
    {
        if (values.Length < 2) return 0;
        double mean = values.Average();
        double sum = 0;
        foreach (var v in values) sum += (v - mean) * (v - mean);
        return Math.Sqrt(sum / (values.Length - 1));
    }

    public static double Cv(double[] values)
    {
        if (values.Length == 0) return 0;
        double m = values.Average();
        return m == 0 ? 0 : StdDev(values) / m;
    }

    public static double Percentile(double[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        double rank = (p / 100.0) * (sorted.Length - 1);
        int lo = (int)Math.Floor(rank);
        int hi = (int)Math.Ceiling(rank);
        if (lo == hi) return sorted[lo];
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (rank - lo);
    }
}