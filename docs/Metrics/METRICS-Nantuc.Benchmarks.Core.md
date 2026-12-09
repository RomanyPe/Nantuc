# Code Metrics Report

Path: `benchmarks/Nantuc.Benchmarks.Core/Nantuc.Benchmarks.Core.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 37 |
| C# files | 5 |
| Total lines | 934 |
| C# classes | 3 |
| C# records | 2 |
| C# enums | 0 |
| Analysed LOC | 83 |
| Cognitive avg | 1.4 |
| Cognitive median | 1 |
| Cognitive p90 | 3 |
| Cognitive max | 5 |
| Cyclomatic avg | 2.4 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 4 |
| Cyclomatic max | 6 |
| MI avg | 83.6 |
| MI minimum | 57.6 |

Highest risk member: `Stats.TrimmedMean` (cognitive 5, cyclomatic 6) — `Stats.cs:49`
Lowest maintainability: `Stats.TrimmedMean` (MI 57.6) — `Stats.cs:49`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 37 |
| Moderate | 6-10 | 0 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 37 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 49 | Stats | TrimmedMean | 5 | 6 | 11 | 1 | 2 | 57.6 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 67 | Stats | GeometricMean | 5 | 5 | 8 | 2 | 1 | 63.2 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 82 | Stats | Skewness | 3 | 4 | 8 | 1 | 1 | 62.4 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 95 | Stats | FirstHalfMean | 3 | 4 | 5 | 1 | 1 | 68.0 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 105 | Stats | SecondHalfMean | 3 | 4 | 5 | 1 | 1 | 67.6 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 15 | Stats | Percentile | 2 | 3 | 7 | 1 | 2 | 63.1 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 26 | Stats | Median | 2 | 3 | 5 | 1 | 1 | 67.4 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 5 | Stats | Mean | 1 | 2 | 1 | 1 | 1 | 88.7 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 7 | Stats | StdDev | 1 | 2 | 4 | 1 | 1 | 70.8 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 35 | Stats | Min | 1 | 2 | 1 | 1 | 1 | 88.7 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 36 | Stats | Max | 1 | 2 | 1 | 1 | 1 | 88.7 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 37 | Stats | Sum | 1 | 2 | 1 | 1 | 1 | 88.7 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 38 | Stats | Range | 1 | 2 | 1 | 1 | 1 | 87.5 |
| benchmarks/Nantuc.Benchmarks.Core/Stats.cs | 42 | Stats | CV | 1 | 2 | 2 | 1 | 1 | 80.9 |
| benchmarks/Nantuc.Benchmarks.Core/StatsResult.cs | 9 | StatsResult | Mean | 1 | 2 | 1 | 1 | 0 | 88.8 |
| benchmarks/Nantuc.Benchmarks.Core/StatsResult.cs | 10 | StatsResult | Median | 1 | 2 | 1 | 1 | 0 | 88.8 |
| benchmarks/Nantuc.Benchmarks.Core/StatsResult.cs | 11 | StatsResult | Min | 1 | 2 | 1 | 1 | 0 | 88.8 |
| benchmarks/Nantuc.Benchmarks.Core/StatsResult.cs | 12 | StatsResult | Max | 1 | 2 | 1 | 1 | 0 | 88.8 |
| benchmarks/Nantuc.Benchmarks.Core/StatsResult.cs | 13 | StatsResult | P1 | 1 | 2 | 1 | 1 | 0 | 88.4 |
| benchmarks/Nantuc.Benchmarks.Core/StatsResult.cs | 14 | StatsResult | P5 | 1 | 2 | 1 | 1 | 0 | 88.4 |

