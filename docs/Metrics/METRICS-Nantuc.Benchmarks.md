# Code Metrics Report

Path: `benchmarks/Nantuc.Benchmarks/Nantuc.Benchmarks.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 34 |
| C# files | 2 |
| Total lines | 810 |
| C# classes | 3 |
| C# records | 2 |
| C# enums | 1 |
| Analysed LOC | 470 |
| Cognitive avg | 2.9 |
| Cognitive median | 1 |
| Cognitive p90 | 7 |
| Cognitive max | 15 |
| Cyclomatic avg | 4.1 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 8 |
| Cyclomatic max | 21 |
| MI avg | 65.8 |
| MI minimum | 35.6 |

Highest risk member: `Program.PrintProgress` (cognitive 15, cyclomatic 16) — `Program.cs:582`
Lowest maintainability: `Program.RunParentIsolated` (MI 35.6) — `Program.cs:229`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 26 |
| Moderate | 6-10 | 5 |
| High | 11-20 | 3 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 34 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| benchmarks/Nantuc.Benchmarks/Program.cs | 582 | Program | PrintProgress | 15 | 16 | 28 | 2 | 13 | 43.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 229 | Program | RunParentIsolated | 13 | 8 | 61 | 3 | 1 | 35.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 152 | Program | RunParentInProcess | 11 | 8 | 53 | 2 | 1 | 37.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 104 | Program | RunChildMode | 7 | 8 | 30 | 1 | 0 | 44.8 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 534 | Program | SaveAndPrint | 7 | 5 | 22 | 3 | 2 | 49.1 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 387 | Program | PrintSummary | 6 | 14 | 26 | 2 | 2 | 45.1 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 320 | Program | MakeChildPsi | 6 | 7 | 27 | 2 | 4 | 47.0 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 425 | Program | AppendBenchReport | 6 | 6 | 39 | 1 | 6 | 42.4 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 647 | Program | ParseArgs | 5 | 21 | 28 | 2 | 1 | 43.8 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 38 | BenchRunner | TryPrepare | 4 | 5 | 20 | 2 | 0 | 50.7 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 55 | Program | Main | 4 | 5 | 8 | 1 | 1 | 64.3 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 518 | Program | AppendIterations | 2 | 3 | 9 | 1 | 3 | 61.8 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 572 | Program | PrintTestHeader | 2 | 3 | 4 | 1 | 6 | 70.2 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 633 | Program | FormatTime | 2 | 3 | 3 | 1 | 1 | 72.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 684 | Program | TryReadInt | 2 | 3 | 10 | 1 | 3 | 59.9 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 26 | BenchRunner | PeakMips | 1 | 2 | 3 | 1 | 0 | 76.7 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 30 | BenchRunner | StepsOnce | 1 | 2 | 1 | 1 | 0 | 88.3 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 32 | BenchRunner | StepsVariance | 1 | 2 | 3 | 2 | 0 | 76.1 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 98 | ListExtensions. | ComputeVariance | 1 | 2 | 3 | 1 | 0 | 74.3 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 640 | Program | SafeWindowWidth | 1 | 2 | 2 | 1 | 0 | 82.0 |

