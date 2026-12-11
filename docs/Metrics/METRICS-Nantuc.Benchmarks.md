# Code Metrics Report

Path: `benchmarks/Nantuc.Benchmarks/Nantuc.Benchmarks.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 34 |
| C# files | 2 |
| Total lines | 867 |
| C# classes | 3 |
| C# records | 2 |
| C# enums | 1 |
| Analysed LOC | 513 |
| Cognitive avg | 3.1 |
| Cognitive median | 1 |
| Cognitive p90 | 11 |
| Cognitive max | 15 |
| Cyclomatic avg | 4.5 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 8 |
| Cyclomatic max | 25 |
| MI avg | 65.1 |
| MI minimum | 34.9 |

Highest risk member: `Program.PrintProgress` (cognitive 15, cyclomatic 16) — `Program.cs:639`
Lowest maintainability: `Program.PrintSummary` (MI 34.9) — `Program.cs:406`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 26 |
| Moderate | 6-10 | 4 |
| High | 11-20 | 4 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 34 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| benchmarks/Nantuc.Benchmarks/Program.cs | 639 | Program | PrintProgress | 15 | 16 | 28 | 2 | 13 | 43.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 233 | Program | RunParentIsolated | 13 | 8 | 61 | 3 | 1 | 35.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 406 | Program | PrintSummary | 12 | 25 | 52 | 2 | 2 | 34.9 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 156 | Program | RunParentInProcess | 11 | 8 | 53 | 2 | 1 | 37.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 108 | Program | RunChildMode | 7 | 8 | 30 | 1 | 0 | 44.8 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 477 | Program | AppendBenchReport | 7 | 7 | 43 | 1 | 6 | 40.5 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 591 | Program | SaveAndPrint | 7 | 5 | 22 | 3 | 2 | 49.1 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 324 | Program | MakeChildPsi | 6 | 7 | 27 | 2 | 4 | 47.0 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 704 | Program | ParseArgs | 5 | 21 | 28 | 2 | 1 | 43.8 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 38 | BenchRunner | TryPrepare | 4 | 5 | 20 | 2 | 0 | 50.7 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 59 | Program | Main | 4 | 5 | 8 | 1 | 1 | 64.3 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 575 | Program | AppendIterations | 2 | 3 | 9 | 1 | 3 | 61.8 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 629 | Program | PrintTestHeader | 2 | 3 | 4 | 1 | 6 | 70.2 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 690 | Program | FormatTime | 2 | 3 | 3 | 1 | 1 | 72.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 741 | Program | TryReadInt | 2 | 3 | 10 | 1 | 3 | 59.9 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 26 | BenchRunner | PeakMips | 1 | 2 | 3 | 1 | 0 | 76.7 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 30 | BenchRunner | StepsOnce | 1 | 2 | 1 | 1 | 0 | 88.3 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 32 | BenchRunner | StepsVariance | 1 | 2 | 3 | 2 | 0 | 76.1 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 98 | ListExtensions. | ComputeVariance | 1 | 2 | 3 | 1 | 0 | 74.3 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 365 | Program | FromRunner | 1 | 2 | 16 | 1 | 1 | 53.4 |

