# Code Metrics Report

Path: `benchmarks/Nantuc.Benchmarks/Nantuc.Benchmarks.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 22 |
| C# files | 2 |
| Total lines | 417 |
| C# classes | 3 |
| C# records | 0 |
| C# enums | 0 |
| Analysed LOC | 233 |
| Cognitive avg | 2.0 |
| Cognitive median | 1 |
| Cognitive p90 | 4 |
| Cognitive max | 13 |
| Cyclomatic avg | 2.9 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 6 |
| Cyclomatic max | 14 |
| MI avg | 73.5 |
| MI minimum | 27.2 |

Highest risk member: `Program.PrintProgress` (cognitive 13, cyclomatic 14) — `Program.cs:180`
Lowest maintainability: `Program.Main` (MI 27.2) — `Program.cs:22`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 20 |
| Moderate | 6-10 | 0 |
| High | 11-20 | 2 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 22 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| benchmarks/Nantuc.Benchmarks/Program.cs | 180 | Program | PrintProgress | 13 | 14 | 24 | 2 | 13 | 45.7 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 22 | Program | Main | 11 | 7 | 111 | 2 | 1 | 27.2 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 41 | BenchRunner | TryPrepare | 4 | 5 | 19 | 2 | 0 | 51.3 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 281 | Program | ParseArgs | 3 | 6 | 9 | 2 | 1 | 61.5 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 170 | Program | PrintTestHeader | 2 | 3 | 4 | 1 | 6 | 70.2 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 225 | Program | FormatTime | 2 | 3 | 3 | 1 | 1 | 72.6 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 263 | Program | AppendIterations | 2 | 3 | 9 | 1 | 3 | 61.7 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 299 | Program | TryReadInt | 2 | 3 | 9 | 1 | 3 | 61.5 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 27 | BenchRunner | PeakMips | 1 | 2 | 3 | 1 | 0 | 76.7 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 32 | BenchRunner | StepsOnce | 1 | 2 | 1 | 1 | 0 | 88.3 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 35 | BenchRunner | StepsVariance | 1 | 2 | 3 | 2 | 0 | 76.1 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 93 | ListExtensions. | ComputeVariance | 1 | 2 | 3 | 1 | 0 | 74.3 |
| benchmarks/Nantuc.Benchmarks/Program.cs | 232 | Program | SafeWindowWidth | 1 | 2 | 2 | 1 | 0 | 82.0 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 20 | BenchRunner | Case | 0 | 1 | 1 | 0 | 0 | 97.8 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 21 | BenchRunner | MipsLogs | 0 | 1 | 1 | 0 | 0 | 97.8 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 22 | BenchRunner | ElapsedSecondsLog | 0 | 1 | 1 | 0 | 0 | 97.8 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 23 | BenchRunner | StepsLogs | 0 | 1 | 1 | 0 | 0 | 97.8 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 70 | BenchRunner | Metric | 0 | 1 | 3 | 0 | 5 | 76.7 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 77 | BenchRunner | RunOnce | 0 | 1 | 1 | 0 | 0 | 88.5 |
| benchmarks/Nantuc.Benchmarks/BenchRunner.cs | 78 | BenchRunner | Warmup | 0 | 1 | 1 | 0 | 0 | 88.0 |

