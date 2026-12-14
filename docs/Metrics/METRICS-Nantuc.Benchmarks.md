# Code Metrics Report

Path: `benchmarks/Nantuc.Benchmarks/Nantuc.Benchmarks.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 35 |
| C# files | 2 |
| Total lines | 887 |
| C# classes | 3 |
| C# records | 2 |
| C# enums | 1 |
| Analysed LOC | 526 |
| Cognitive avg | 2.9 |
| Cognitive median | 1 |
| Cognitive p90 | 7 |
| Cognitive max | 15 |
| Cyclomatic avg | 4.5 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 8 |
| Cyclomatic max | 26 |
| MI avg | 65.2 |
| MI minimum | 32.9 |

Highest risk member: `Program.PrintProgress` (cognitive 15, cyclomatic 16) — `Program.cs:660`
Lowest maintainability: `Program.PrintSummary` (MI 32.9) — `Program.cs:410`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 28 |
| Moderate | 6-10 | 4 |
| High | 11-20 | 3 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 35 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| benchmarks/Nantuc.Benchmarks/Program.cs | 660 | Program | PrintProgress | 15 | 16 | 28 | 2 | 13 | 43.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 234 | Program | RunParentIsolated | 13 | 8 | 61 | 3 | 1 | 35.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 157 | Program | RunParentInProcess | 11 | 8 | 53 | 2 | 1 | 37.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 109 | Program | RunChildMode | 7 | 8 | 30 | 1 | 0 | 44.8 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 498 | Program | AppendBenchReport | 7 | 7 | 43 | 1 | 6 | 40.4 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 612 | Program | SaveAndPrint | 7 | 5 | 22 | 3 | 2 | 49.1 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 325 | Program | MakeChildPsi | 6 | 7 | 27 | 2 | 4 | 47.0 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 725 | Program | ParseArgs | 5 | 21 | 28 | 2 | 1 | 43.8 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 410 | Program | PrintSummary | 4 | 26 | 60 | 2 | 2 | 32.9 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 37 | BenchRunner | TryPrepare | 4 | 5 | 20 | 2 | 0 | 50.7 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 60 | Program | Main | 4 | 5 | 8 | 1 | 1 | 64.3 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 491 | Program | FormatRatio | 2 | 3 | 3 | 1 | 2 | 75.1 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 596 | Program | AppendIterations | 2 | 3 | 9 | 1 | 3 | 61.8 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 650 | Program | PrintTestHeader | 2 | 3 | 4 | 1 | 6 | 70.2 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 711 | Program | FormatTime | 2 | 3 | 3 | 1 | 1 | 72.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 762 | Program | TryReadInt | 2 | 3 | 10 | 1 | 3 | 59.9 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 25 | BenchRunner | PeakMips | 1 | 2 | 3 | 1 | 0 | 76.7 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 29 | BenchRunner | StepsOnce | 1 | 2 | 1 | 1 | 0 | 88.3 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 31 | BenchRunner | StepsVariance | 1 | 2 | 3 | 2 | 0 | 76.1 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 97 | ListExtensions. | ComputeVariance | 1 | 2 | 3 | 1 | 0 | 74.3 |

