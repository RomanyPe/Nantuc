using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Nantuc.Benchmarks.BenchmarkDotNet;

/// <summary>
/// Печатает ту же подробную статистику ВМ, что и самописный бенчмарк:
/// Elapsed (ns) и MIPS — mean/trim/median/min/max/percentiles/stddev/CV/N + JIT impact.
/// </summary>
public sealed class NantucStatsExporter : IExporter
{
    public string Name => "nantuc-vm-stats.txt";

    public void ExportToLog(Summary summary, ILogger logger)
    {
        if (NantucStatsStore.StepsPerCase.IsEmpty) return;
        WriteAll(summary,
            line => logger.WriteLineInfo(line),
            () => logger.WriteLine());
    }

    public IEnumerable<string> ExportToFiles(Summary summary, ILogger consoleLogger)
    {
        if (NantucStatsStore.StepsPerCase.IsEmpty) yield break;

        var path = Path.Combine(summary.ResultsDirectoryPath, "nantuc-vm-stats.txt");
        using (var writer = new StreamWriter(path))
        {
            WriteAll(summary, line => writer.WriteLine(line), () => writer.WriteLine());
        }
        yield return path;
    }

    private static void WriteAll(Summary summary, Action<string> info, Action blank)
    {
        foreach (var report in summary.Reports)
        {
            var caseName = NantucStatsHelper.ExtractCaseName(report.BenchmarkCase);
            if (caseName is null) continue;
            if (!NantucStatsStore.StepsPerCase.TryGetValue(caseName, out var steps) || steps <= 0) continue;
            var ns = NantucStatsHelper.GetNsValues(report);
            if (ns.Length == 0) continue;

            blank();
            info($"=== VM statistics: {caseName} ===");
            blank();

            WriteStats(info, "Elapsed (ns)", ns);

            var mips = ns.Select(t => steps * 1000.0 / Math.Max(1e-9, t)).ToArray();
            WriteStats(info, "MIPS", mips);

            var sorted = ns.OrderBy(x => x).ToArray();
            info($"  Instructions / run:    {steps,14:N0}");
            info($"  Peak MIPS:             {steps * 1000.0 / sorted[0],14:F2}");
            info($"  Trim10 MIPS:           {steps * 1000.0 / NantucStatsHelper.TrimmedMean(sorted, 10),14:F2}");
            info($"  Median MIPS:           {steps * 1000.0 / NantucStatsHelper.Median(sorted),14:F2}");
            info($"  ns / instruction:      {ns.Average() / steps,14:F4}");

            int half = ns.Length / 2;
            double first = ns.Take(half).Average();
            double second = ns.Skip(ns.Length - half).Average();
            double jit = second == 0 ? 0 : (first - second) / second * 100.0;
            info($"  JIT/warmup impact:     {jit,14:+0.0;-0.0;0.0}%");
            blank();
        }
    }

    private static void WriteStats(Action<string> info, string label, double[] values)
    {
        if (values.Length == 0) return;
        var sorted = values.OrderBy(x => x).ToArray();
        double mean = values.Average();
        double median = NantucStatsHelper.Median(sorted);
        double std = NantucStatsHelper.StdDev(values);
        double cv = mean == 0 ? 0 : std / mean * 100.0;

        info($"  {label}:");
        info($"    mean:        {mean,14:F4}");
        info($"    trim 5%:     {NantucStatsHelper.TrimmedMean(sorted, 5),14:F4}");
        info($"    trim 10%:    {NantucStatsHelper.TrimmedMean(sorted, 10),14:F4}");
        info($"    median:      {median,14:F4}");
        info($"    min:         {sorted[0],14:F4}");
        info($"    p1:          {NantucStatsHelper.Percentile(sorted, 1),14:F4}");
        info($"    p5:          {NantucStatsHelper.Percentile(sorted, 5),14:F4}");
        info($"    p25:         {NantucStatsHelper.Percentile(sorted, 25),14:F4}");
        info($"    p75:         {NantucStatsHelper.Percentile(sorted, 75),14:F4}");
        info($"    p95:         {NantucStatsHelper.Percentile(sorted, 95),14:F4}");
        info($"    p99:         {NantucStatsHelper.Percentile(sorted, 99),14:F4}");
        info($"    max:         {sorted[^1],14:F4}");
        info($"    stddev:      {std,14:F4}");
        info($"    CV:          {cv,14:F2}%");
        info($"    N:           {values.Length,14}");
        info("");
    }
}