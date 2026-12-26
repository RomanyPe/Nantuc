# Code Metrics Report

Path: `src/Nantuc.CLI/Nantuc.CLI.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 57 |
| C# files | 14 |
| Total lines | 1034 |
| C# classes | 11 |
| C# records | 0 |
| C# enums | 1 |
| Analysed LOC | 417 |
| Cognitive avg | 1.6 |
| Cognitive median | 1 |
| Cognitive p90 | 4 |
| Cognitive max | 11 |
| Cyclomatic avg | 3.8 |
| Cyclomatic median | 3 |
| Cyclomatic p90 | 8 |
| Cyclomatic max | 27 |
| MI avg | 71.1 |
| MI minimum | 41.5 |

Highest risk member: `LibCommand.Add` (cognitive 11, cyclomatic 8) — `LibCommand.cs:21`
Lowest maintainability: `RunCommandHelpers.TryParseRamSize` (MI 41.5) — `RunCommandHelpers.cs:52`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 52 |
| Moderate | 6-10 | 4 |
| High | 11-20 | 1 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 57 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.CLI/Commands/LibCommand.cs | 21 | LibCommand | Add | 11 | 8 | 27 | 2 | 1 | 47.0 |
| src/Nantuc.CLI/Commands/DisassembleCommand.cs | 57 | DisassembleCommand | Execute | 6 | 10 | 20 | 2 | 0 | 50.6 |
| src/Nantuc.CLI/Commands/RunCommand.cs | 170 | RunCommand | TryGetOptionalFilePath | 6 | 7 | 14 | 1 | 6 | 55.5 |
| src/Nantuc.CLI/Commands/CompileCommand.cs | 38 | CompileCommand | Execute | 6 | 6 | 21 | 2 | 0 | 50.8 |
| src/Nantuc.CLI/Commands/DisassembleCommand.cs | 18 | DisassembleCommand | TryCreate | 6 | 6 | 17 | 2 | 5 | 52.7 |
| src/Nantuc.CLI/Commands/RunCommand.cs | 52 | RunCommand | Execute | 4 | 5 | 26 | 1 | 0 | 46.7 |
| src/Nantuc.CLI/Commands/RunCommand.cs | 119 | RunCommand | TryCreate | 4 | 5 | 29 | 1 | 5 | 48.2 |
| src/Nantuc.CLI/CLIHelper.cs | 14 | CLIHelper | TryGetArgByFlag | 4 | 4 | 7 | 2 | 3 | 65.2 |
| src/Nantuc.CLI/Commands/LibCommand.cs | 94 | LibCommand | Exist | 3 | 4 | 7 | 1 | 1 | 65.0 |
| src/Nantuc.CLI/CLIHelper.cs | 8 | CLIHelper | HaveFlag | 3 | 3 | 2 | 2 | 2 | 81.1 |
| src/Nantuc.CLI/CliApplication.cs | 20 | CliApplication | Run | 2 | 13 | 14 | 1 | 1 | 55.5 |
| src/Nantuc.CLI/Commands/RunCommand.cs | 17 | RunCommand | GetDevicePortSize | 2 | 4 | 4 | 1 | 1 | 70.8 |
| src/Nantuc.CLI/Commands/RunCommand.cs | 25 | RunCommand | GetPortSize | 2 | 4 | 4 | 1 | 1 | 70.8 |
| src/Nantuc.CLI/Commands/RunCommand.cs | 34 | RunCommand | GetRamSize | 2 | 4 | 4 | 1 | 1 | 70.8 |
| src/Nantuc.CLI/Commands/RunCommand.cs | 43 | RunCommand | GetLimitSteps | 2 | 4 | 4 | 1 | 1 | 71.0 |
| src/Nantuc.CLI/CliApplication.cs | 43 | CliApplication | RunDisassemble | 2 | 3 | 4 | 1 | 1 | 71.6 |
| src/Nantuc.CLI/CliApplication.cs | 69 | CliApplication | RunCompile | 2 | 3 | 7 | 1 | 1 | 65.9 |
| src/Nantuc.CLI/CliApplication.cs | 85 | CliApplication | RunRun | 2 | 3 | 7 | 1 | 1 | 65.8 |
| src/Nantuc.CLI/Commands/LibCommand.cs | 75 | LibCommand | Remove | 2 | 3 | 9 | 1 | 1 | 62.4 |
| src/Nantuc.CLI/Commands/LibCommand.cs | 108 | LibCommand | List | 2 | 3 | 7 | 1 | 0 | 66.4 |

