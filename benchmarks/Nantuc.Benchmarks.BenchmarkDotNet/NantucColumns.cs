using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Nantuc.Benchmarks.BenchmarkDotNet;

public sealed class NantucColumnProvider : IColumnProvider
{
    private static readonly IColumn[] Columns =
    [
        new InstructionsColumn(),
        new PeakMipsColumn(),
        new TrimmedMipsColumn(5),
        new TrimmedMipsColumn(10),
        new MedianMipsColumn(),
        new NsPerInstructionColumn(),
        new MipsCvColumn(),
        new JitImpactColumn(),
    ];

    public IEnumerable<IColumn> GetColumns(Summary summary) => Columns;
}

internal abstract class StepsBasedColumn : IColumn
{
    public abstract string Id { get; }
    public abstract string ColumnName { get; }
    public bool AlwaysShow => true;
    public ColumnCategory Category => ColumnCategory.Custom;
    public int PriorityInCategory => 0;
    public bool IsNumeric => true;
    public abstract UnitType UnitType { get; }
    public abstract string Legend { get; }

    public bool IsAvailable(Summary summary) => true;
    public bool IsDefault(Summary summary, BenchmarkCase benchmarkCase) => false;

    public string GetValue(Summary summary, BenchmarkCase benchmarkCase)
        => GetValue(summary, benchmarkCase, SummaryStyle.Default);

    public string GetValue(Summary summary, BenchmarkCase benchmarkCase, SummaryStyle style)
    {
        var caseName = NantucStatsHelper.ExtractCaseName(benchmarkCase);
        if (caseName is null) return "N/A";
        if (!NantucStatsStore.StepsPerCase.TryGetValue(caseName, out var steps) || steps <= 0) return "N/A";

        var report = summary.Reports.FirstOrDefault(r => r.BenchmarkCase == benchmarkCase);
        if (report is null) return "N/A";
        var ns = NantucStatsHelper.GetNsValues(report);
        if (ns.Length == 0) return "N/A";

        return Format(Compute(steps, ns));
    }

    protected abstract double Compute(long steps, double[] ns);
    protected abstract string Format(double value);
}

internal sealed class InstructionsColumn : StepsBasedColumn
{
    public override string Id => "StepsOnce";
    public override string ColumnName => "Instructions";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "Instructions per run (StepsOnce)";
    protected override double Compute(long steps, double[] _) => steps;
    protected override string Format(double v) => v.ToString("N0", CultureInfo.InvariantCulture);
}

internal sealed class PeakMipsColumn : StepsBasedColumn
{
    public override string Id => "PeakMips";
    public override string ColumnName => "Peak MIPS";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "StepsOnce * 1000 / MinElapsedNs";
    protected override double Compute(long steps, double[] ns) => steps * 1000.0 / Math.Max(1e-9, ns.Min());
    protected override string Format(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
}

internal sealed class TrimmedMipsColumn(int trimPercent) : StepsBasedColumn
{
    public override string Id => $"Trim{trimPercent}Mips";
    public override string ColumnName => $"MIPS trim{trimPercent}%";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => $"StepsOnce * 1000 / TrimmedMeanNs({trimPercent}%)";
    protected override double Compute(long steps, double[] ns)
    {
        var sorted = ns.OrderBy(x => x).ToArray();
        var tm = NantucStatsHelper.TrimmedMean(sorted, trimPercent);
        return steps * 1000.0 / Math.Max(1e-9, tm);
    }
    protected override string Format(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
}

internal sealed class MedianMipsColumn : StepsBasedColumn
{
    public override string Id => "MedianMips";
    public override string ColumnName => "Median MIPS";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "StepsOnce * 1000 / MedianNs";
    protected override double Compute(long steps, double[] ns)
    {
        var sorted = ns.OrderBy(x => x).ToArray();
        return steps * 1000.0 / Math.Max(1e-9, NantucStatsHelper.Median(sorted));
    }
    protected override string Format(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
}

internal sealed class NsPerInstructionColumn : StepsBasedColumn
{
    public override string Id => "NsPerInsn";
    public override string ColumnName => "ns / insn";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "MeanElapsedNs / StepsOnce";
    protected override double Compute(long steps, double[] ns) => ns.Average() / Math.Max(1L, steps);
    protected override string Format(double v) => v.ToString("F4", CultureInfo.InvariantCulture);
}

internal sealed class MipsCvColumn : StepsBasedColumn
{
    public override string Id => "MipsCv";
    public override string ColumnName => "MIPS CV %";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "Коэффициент вариации MIPS по итерациям";
    protected override double Compute(long steps, double[] ns)
    {
        var mips = ns.Select(t => steps * 1000.0 / Math.Max(1e-9, t)).ToArray();
        return NantucStatsHelper.Cv(mips) * 100.0;
    }
    protected override string Format(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
}

internal sealed class JitImpactColumn : StepsBasedColumn
{
    public override string Id => "JitImpact";
    public override string ColumnName => "JIT impact";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "(1stHalf - 2ndHalf) / 2ndHalf * 100 (elapsed)";
    protected override double Compute(long steps, double[] ns)
    {
        if (ns.Length < 2) return 0;
        int half = ns.Length / 2;
        double first = ns.Take(half).Average();
        double second = ns.Skip(ns.Length - half).Average();
        return second == 0 ? 0 : (first - second) / second * 100.0;
    }
    protected override string Format(double v) => v.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);
}