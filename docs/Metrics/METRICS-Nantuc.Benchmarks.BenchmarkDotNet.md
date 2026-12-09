# Code Metrics Report

Path: `benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/Nantuc.Benchmarks.BenchmarkDotNet.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 70 |
| C# files | 9 |
| Total lines | 1235 |
| C# classes | 16 |
| C# records | 1 |
| C# enums | 0 |
| Analysed LOC | 184 |
| Cognitive avg | 0.6 |
| Cognitive median | 0 |
| Cognitive p90 | 2 |
| Cognitive max | 10 |
| Cyclomatic avg | 1.5 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 3 |
| Cyclomatic max | 7 |
| MI avg | 87.5 |
| MI minimum | 46.9 |

Highest risk member: `NantucStatsExporter.WriteAll` (cognitive 10, cyclomatic 7) — `NantucStatsExporter.cs:39`
Lowest maintainability: `NantucStatsExporter.WriteAll` (MI 46.9) — `NantucStatsExporter.cs:39`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 68 |
| Moderate | 6-10 | 2 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 70 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStatsExporter.cs | 39 | NantucStatsExporter | WriteAll | 10 | 7 | 24 | 2 | 3 | 46.9 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStats.cs | 17 | NantucStatsHelper | ExtractCaseName | 9 | 7 | 8 | 2 | 1 | 61.8 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 45 | StepsBasedColumn | GetValue | 5 | 6 | 8 | 1 | 3 | 61.6 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStats.cs | 42 | NantucStatsHelper | TrimmedMean | 3 | 4 | 7 | 1 | 2 | 63.2 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucBenchmarks.cs | 24 | NantucBenchmarks | GlobalSetup | 2 | 4 | 15 | 1 | 0 | 53.3 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 142 | JitImpactColumn | Compute | 2 | 3 | 5 | 1 | 2 | 67.7 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStats.cs | 34 | NantucStatsHelper | Median | 2 | 3 | 4 | 1 | 1 | 70.5 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStats.cs | 53 | NantucStatsHelper | StdDev | 2 | 3 | 5 | 1 | 1 | 68.3 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStats.cs | 62 | NantucStatsHelper | Cv | 2 | 3 | 3 | 1 | 1 | 75.3 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStats.cs | 69 | NantucStatsHelper | Percentile | 2 | 3 | 6 | 1 | 2 | 65.3 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStatsExporter.cs | 74 | NantucStatsExporter | WriteStats | 2 | 3 | 23 | 1 | 3 | 48.0 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStatsExporter.cs | 19 | NantucStatsExporter | ExportToLog | 1 | 2 | 4 | 1 | 2 | 73.7 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStatsExporter.cs | 27 | NantucStatsExporter | ExportToFiles | 1 | 2 | 5 | 1 | 2 | 68.6 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 42 | StepsBasedColumn | GetValue | 1 | 1 | 1 | 0 | 2 | 90.8 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucBenchmarks.cs | 47 | NantucBenchmarks | GlobalCleanup | 0 | 2 | 1 | 0 | 0 | 92.3 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/BenchCase.cs | 10 | BenchCase | ToString | 0 | 1 | 1 | 0 | 0 | 91.5 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucBenchmarkConfig.cs | 7 | NantucBenchmarkConfig | NantucBenchmarkConfig.ctor | 0 | 1 | 2 | 0 | 0 | 85.3 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucBenchmarks.cs | 21 | NantucBenchmarks | Cases | 0 | 1 | 2 | 0 | 0 | 82.7 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucBenchmarks.cs | 50 | NantucBenchmarks | RunVm | 0 | 1 | 5 | 1 | 0 | 68.4 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 25 | NantucColumnProvider | GetColumns | 0 | 1 | 1 | 0 | 1 | 97.8 |

