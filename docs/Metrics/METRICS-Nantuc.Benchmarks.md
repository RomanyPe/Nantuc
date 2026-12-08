# Code Metrics Report

Path: `benchmarks/Nantuc.Benchmarks/Nantuc.Benchmarks.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 38 |
| C# files | 7 |
| Total lines | 1367 |
| C# classes | 6 |
| C# records | 2 |
| C# enums | 0 |
| Analysed LOC | 316 |
| Cognitive avg | 2.0 |
| Cognitive median | 1 |
| Cognitive p90 | 5 |
| Cognitive max | 13 |
| Cyclomatic avg | 2.9 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 6 |
| Cyclomatic max | 14 |
| MI avg | 73.7 |
| MI minimum | 27.2 |

Highest risk member: `Program.PrintProgress` (cognitive 13, cyclomatic 14) — `Program.cs:179`
Lowest maintainability: `Program.Main` (MI 27.2) — `Program.cs:21`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 36 |
| Moderate | 6-10 | 0 |
| High | 11-20 | 2 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 38 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| benchmarks/Nantuc.Benchmarks/Program.cs | 179 | Program | PrintProgress | 13 | 14 | 24 | 2 | 13 | 45.7 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 21 | Program | Main | 11 | 7 | 111 | 2 | 1 | 27.2 |
| benchmarks/Nantuc.Benchmarks/Stats.cs | 49 | Stats | TrimmedMean | 5 | 6 | 11 | 1 | 2 | 57.6 |
| benchmarks/Nantuc.Benchmarks/Stats.cs | 67 | Stats | GeometricMean | 5 | 5 | 8 | 2 | 1 | 63.2 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 39 | BenchRunner | TryPrepare | 4 | 5 | 17 | 2 | 0 | 53.1 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 280 | Program | ParseArgs | 3 | 6 | 9 | 2 | 1 | 61.5 |
| benchmarks/Nantuc.Benchmarks/Stats.cs | 82 | Stats | Skewness | 3 | 4 | 8 | 1 | 1 | 62.4 |
| benchmarks/Nantuc.Benchmarks/Stats.cs | 95 | Stats | FirstHalfMean | 3 | 4 | 5 | 1 | 1 | 68.0 |
| benchmarks/Nantuc.Benchmarks/Stats.cs | 105 | Stats | SecondHalfMean | 3 | 4 | 5 | 1 | 1 | 67.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 169 | Program | PrintTestHeader | 2 | 3 | 4 | 1 | 6 | 70.2 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 224 | Program | FormatTime | 2 | 3 | 3 | 1 | 1 | 72.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 262 | Program | AppendIterations | 2 | 3 | 9 | 1 | 3 | 61.7 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 298 | Program | TryReadInt | 2 | 3 | 9 | 1 | 3 | 61.5 |
| benchmarks/Nantuc.Benchmarks/Stats.cs | 15 | Stats | Percentile | 2 | 3 | 7 | 1 | 2 | 63.1 |
| benchmarks/Nantuc.Benchmarks/Stats.cs | 26 | Stats | Median | 2 | 3 | 5 | 1 | 1 | 67.4 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 25 | BenchRunner | PeakMips | 1 | 2 | 3 | 1 | 0 | 76.7 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 30 | BenchRunner | StepsOnce | 1 | 2 | 1 | 1 | 0 | 88.3 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 33 | BenchRunner | StepsVariance | 1 | 2 | 3 | 2 | 0 | 76.1 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 89 | ListExtensions. | ComputeVariance | 1 | 2 | 3 | 1 | 0 | 74.3 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 231 | Program | SafeWindowWidth | 1 | 2 | 2 | 1 | 0 | 82.0 |

