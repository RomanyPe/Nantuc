using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using Nantuc.Benchmarks.Core;

namespace Nantuc.Benchmarks.BenchmarkDotNet;

/// <summary>
/// Печатает подробную статистику ВМ: Elapsed (ns) и MIPS —
/// mean/trim/median/min/max/percentiles/stddev/CV/IQR/range/geo/skew/N + JIT impact.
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

            var elapsed = StatsResult.From(ns);
            var mips = StatsResult.From(NantucStatsHelper.GetMipsValues(ns, steps));

            blank();
            info($"=== VM statistics: {caseName} ===");
            blank();

            WriteStats(info, "Elapsed (ns)", elapsed);
            WriteStats(info, "MIPS", mips);

            double jit = elapsed.SecondHalfMean == 0
                ? 0
                : (elapsed.FirstHalfMean - elapsed.SecondHalfMean) / elapsed.SecondHalfMean * 100.0;

            info($"  Instructions / run:    {steps,14:N0}");
            info($"  Peak MIPS:             {mips.Max,14:F2}");
            info($"  Trim10 MIPS:           {mips.TrimmedMean10,14:F2}");
            info($"  Median MIPS:           {mips.Median,14:F2}");
            info($"  ns / instruction:      {elapsed.Mean / steps,14:F4}");
            info($"  JIT/warmup impact:     {jit,14:+0.0;-0.0;0.0}%");
            blank();
        }
    }

    private static void WriteStats(Action<string> info, string label, StatsResult s)
    {
        info($"  {label}:");
        info($"    mean:        {s.Mean,14:F4}");
        info($"    trim 5%:     {s.TrimmedMean5,14:F4}");
        info($"    trim 10%:    {s.TrimmedMean10,14:F4}");
        info($"    median:      {s.Median,14:F4}");
        info($"    min:         {s.Min,14:F4}");
        info($"    p1:          {s.P1,14:F4}");
        info($"    p5:          {s.P5,14:F4}");
        info($"    p25:         {s.P25,14:F4}");
        info($"    p75:         {s.P75,14:F4}");
        info($"    p95:         {s.P95,14:F4}");
        info($"    p99:         {s.P99,14:F4}");
        info($"    max:         {s.Max,14:F4}");
        info($"    stddev:      {s.StdDev,14:F4}");
        info($"    CV:          {s.CV * 100,14:F2}%");
        info($"    IQR:         {s.IQR,14:F4}");
        info($"    range:       {s.Range,14:F4}");
        info($"    geometric:   {s.GeometricMean,14:F4}");
        info($"    skewness:    {s.Skewness,14:F4}");
        info($"    N:           {s.N,14}");
        info("");
    }
}