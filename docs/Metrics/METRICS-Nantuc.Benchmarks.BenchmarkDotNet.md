# Code Metrics Report

Path: `benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/Nantuc.Benchmarks.BenchmarkDotNet.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 65 |
| C# files | 6 |
| Total lines | 389 |
| C# classes | 14 |
| C# records | 0 |
| C# enums | 0 |
| Analysed LOC | 152 |
| Cognitive avg | 0.5 |
| Cognitive median | 0 |
| Cognitive p90 | 1 |
| Cognitive max | 10 |
| Cyclomatic avg | 1.4 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 2 |
| Cyclomatic max | 7 |
| MI avg | 89.3 |
| MI minimum | 48.3 |

Highest risk member: `NantucStatsExporter.WriteAll` (cognitive 10, cyclomatic 7) — `NantucStatsExporter.cs:36`
Lowest maintainability: `NantucStatsExporter.WriteAll` (MI 48.3) — `NantucStatsExporter.cs:36`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 63 |
| Moderate | 6-10 | 2 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 65 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStatsExporter.cs | 36 | NantucStatsExporter | WriteAll | 10 | 7 | 23 | 2 | 3 | 48.3 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStats.cs | 16 | NantucStatsHelper | ExtractCaseName | 9 | 7 | 8 | 2 | 1 | 61.8 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 43 | StepsBasedColumn | GetValue | 5 | 6 | 8 | 1 | 3 | 61.4 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucBenchmarks.cs | 60 | NantucBenchmarks | GlobalSetup | 2 | 4 | 14 | 1 | 0 | 54.2 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 144 | JitImpactColumn | Compute | 2 | 3 | 2 | 1 | 3 | 78.7 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 90 | TrimmedMipsColumn | Compute | 1 | 3 | 6 | 1 | 3 | 67.5 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStatsExporter.cs | 16 | NantucStatsExporter | ExportToLog | 1 | 2 | 4 | 1 | 2 | 73.7 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucStatsExporter.cs | 24 | NantucStatsExporter | ExportToFiles | 1 | 2 | 5 | 1 | 2 | 68.6 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 40 | StepsBasedColumn | GetValue | 1 | 1 | 1 | 0 | 2 | 90.8 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucBenchmarks.cs | 81 | NantucBenchmarks | GlobalCleanup | 0 | 2 | 1 | 0 | 0 | 92.3 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucBenchmarkConfig.cs | 7 | NantucBenchmarkConfig | NantucBenchmarkConfig.ctor | 0 | 1 | 2 | 0 | 0 | 85.3 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucBenchmarks.cs | 57 | NantucBenchmarks | Cases | 0 | 1 | 2 | 0 | 0 | 84.5 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucBenchmarks.cs | 84 | NantucBenchmarks | RunVm | 0 | 1 | 4 | 0 | 0 | 71.3 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 23 | NantucColumnProvider | GetColumns | 0 | 1 | 1 | 0 | 1 | 97.8 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 30 | StepsBasedColumn | AlwaysShow | 0 | 1 | 1 | 0 | 0 | 97.8 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 31 | StepsBasedColumn | Category | 0 | 1 | 1 | 0 | 0 | 93.5 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 32 | StepsBasedColumn | PriorityInCategory | 0 | 1 | 1 | 0 | 0 | 97.8 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 33 | StepsBasedColumn | IsNumeric | 0 | 1 | 1 | 0 | 0 | 97.8 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 37 | StepsBasedColumn | IsAvailable | 0 | 1 | 1 | 0 | 1 | 97.8 |
| benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/NantucColumns.cs | 38 | StepsBasedColumn | IsDefault | 0 | 1 | 1 | 0 | 2 | 97.8 |

