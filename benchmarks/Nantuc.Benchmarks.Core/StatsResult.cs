namespace Nantuc.Benchmarks.Core;

public readonly record struct StatsResult(IReadOnlyList<double> Values)
{
    public static StatsResult From(IReadOnlyList<double> v) => new(v);

    public int N => Values?.Count ?? 0;

    public double Mean => N == 0 ? 0 : Stats.Mean(Values);
    public double Median => N == 0 ? 0 : Stats.Median(Values);
    public double Min => N == 0 ? 0 : Stats.Min(Values);
    public double Max => N == 0 ? 0 : Stats.Max(Values);
    public double P1 => N == 0 ? 0 : Stats.Percentile(Values, 1);
    public double P5 => N == 0 ? 0 : Stats.Percentile(Values, 5);
    public double P25 => N == 0 ? 0 : Stats.Percentile(Values, 25);
    public double P75 => N == 0 ? 0 : Stats.Percentile(Values, 75);
    public double P95 => N == 0 ? 0 : Stats.Percentile(Values, 95);
    public double P99 => N == 0 ? 0 : Stats.Percentile(Values, 99);
    public double StdDev => N == 0 ? 0 : Stats.StdDev(Values);
    public double CV => N == 0 ? 0 : Stats.CV(Values);
    public double IQR => N == 0 ? 0 : Stats.IQR(Values);
    public double Range => N == 0 ? 0 : Stats.Range(Values);
    public double TrimmedMean5 => N == 0 ? 0 : Stats.TrimmedMean(Values, 5);
    public double TrimmedMean10 => N == 0 ? 0 : Stats.TrimmedMean(Values, 10);
    public double GeometricMean => N == 0 ? 0 : Stats.GeometricMean(Values);
    public double Skewness => N == 0 ? 0 : Stats.Skewness(Values);
    public double FirstHalfMean => N == 0 ? 0 : Stats.FirstHalfMean(Values);
    public double SecondHalfMean => N == 0 ? 0 : Stats.SecondHalfMean(Values);
}