using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using Nantuc.Benchmarks.Core;
using System.Globalization;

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

        return Format(Compute(steps, ns, StatsResult.From(ns)));
    }

    protected abstract double Compute(long steps, double[] ns, StatsResult elapsed);
    protected abstract string Format(double value);
}

internal sealed class InstructionsColumn : StepsBasedColumn
{
    public override string Id => "StepsOnce";
    public override string ColumnName => "Instructions";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "Instructions per run (StepsOnce)";
    protected override double Compute(long steps, double[] ns, StatsResult elapsed) => steps;
    protected override string Format(double v) => v.ToString("N0", CultureInfo.InvariantCulture);
}

internal sealed class PeakMipsColumn : StepsBasedColumn
{
    public override string Id => "PeakMips";
    public override string ColumnName => "Peak MIPS";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "StepsOnce * 1000 / MinElapsedNs";
    protected override double Compute(long steps, double[] ns, StatsResult elapsed)
        => steps * 1000.0 / Math.Max(1e-9, elapsed.Min);
    protected override string Format(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
}

internal sealed class TrimmedMipsColumn(int trimPercent) : StepsBasedColumn
{
    public override string Id => $"Trim{trimPercent}Mips";
    public override string ColumnName => $"MIPS trim{trimPercent}%";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => $"StepsOnce * 1000 / TrimmedMeanNs({trimPercent}%)";

    protected override double Compute(long steps, double[] ns, StatsResult elapsed)
    {
        double trimmed = trimPercent switch
        {
            5 => elapsed.TrimmedMean5,
            10 => elapsed.TrimmedMean10,
            _ => Stats.TrimmedMean(ns, trimPercent),
        };
        return steps * 1000.0 / Math.Max(1e-9, trimmed);
    }
    protected override string Format(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
}

internal sealed class MedianMipsColumn : StepsBasedColumn
{
    public override string Id => "MedianMips";
    public override string ColumnName => "Median MIPS";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "StepsOnce * 1000 / MedianNs";
    protected override double Compute(long steps, double[] ns, StatsResult elapsed)
        => steps * 1000.0 / Math.Max(1e-9, elapsed.Median);
    protected override string Format(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
}

internal sealed class NsPerInstructionColumn : StepsBasedColumn
{
    public override string Id => "NsPerInsn";
    public override string ColumnName => "ns / insn";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "MeanElapsedNs / StepsOnce";
    protected override double Compute(long steps, double[] ns, StatsResult elapsed)
        => elapsed.Mean / Math.Max(1L, steps);
    protected override string Format(double v) => v.ToString("F4", CultureInfo.InvariantCulture);
}

internal sealed class MipsCvColumn : StepsBasedColumn
{
    public override string Id => "MipsCv";
    public override string ColumnName => "MIPS CV %";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "Коэффициент вариации MIPS по итерациям";

    // CV(elapsed) != CV(mips): 1/x нелинейно, поэтому считаем CV уже по MIPS-значениям.
    protected override double Compute(long steps, double[] ns, StatsResult elapsed)
        => StatsResult.From(NantucStatsHelper.GetMipsValues(ns, steps)).CV * 100.0;
    protected override string Format(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
}

internal sealed class JitImpactColumn : StepsBasedColumn
{
    public override string Id => "JitImpact";
    public override string ColumnName => "JIT impact";
    public override UnitType UnitType => UnitType.Dimensionless;
    public override string Legend => "(1stHalf - 2ndHalf) / 2ndHalf * 100 (elapsed)";
    protected override double Compute(long steps, double[] ns, StatsResult elapsed)
    {
        if (elapsed.N < 2 || elapsed.SecondHalfMean == 0) return 0;
        return (elapsed.FirstHalfMean - elapsed.SecondHalfMean) / elapsed.SecondHalfMean * 100.0;
    }
    protected override string Format(double v) => v.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);
}