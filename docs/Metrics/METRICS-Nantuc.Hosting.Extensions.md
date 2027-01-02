# Code Metrics Report

Path: `src/Nantuc.Hosting.Extension/Nantuc.Hosting.Extensions.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 288 |
| C# files | 38 |
| Total lines | 5061 |
| C# classes | 30 |
| C# records | 8 |
| C# enums | 5 |
| Analysed LOC | 1514 |
| Cognitive avg | 1.4 |
| Cognitive median | 0 |
| Cognitive p90 | 5 |
| Cognitive max | 15 |
| Cyclomatic avg | 2.7 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 6 |
| Cyclomatic max | 50 |
| MI avg | 77.5 |
| MI minimum | 36.4 |

Highest risk member: `Debugger.Continue` (cognitive 15, cyclomatic 13) — `Debugger.cs:168`
Lowest maintainability: `NanasmDecompiler.FormatInstruction` (MI 36.4) — `NanasmDecompiler.cs:186`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 266 |
| Moderate | 6-10 | 14 |
| High | 11-20 | 8 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 288 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Hosting.Extension/Debugging/Debugger.cs | 168 | Debugger | Continue | 15 | 13 | 22 | 3 | 1 | 49.2 |
| src/Nantuc.Hosting.Extension/Debugging/Debugger.cs | 104 | Debugger | StepOver | 13 | 13 | 20 | 2 | 0 | 50.3 |
| src/Nantuc.Hosting.Extension/Execution/HostExtensions.cs | 32 | HostRunExtensions. | RunAndKeep | 13 | 13 | 34 | 2 | 8 | 41.6 |
| src/Nantuc.Hosting.Extension/Execution/HostExtensions.cs | 129 | HostRunExtensions. | AsyncRunAndKeep | 13 | 13 | 34 | 2 | 9 | 41.6 |
| src/Nantuc.Hosting.Extension/Bytecode/BytecodeExtension.cs | 20 | BytecodeExtension. | GetOpCodeSafety | 13 | 10 | 32 | 3 | 0 | 45.0 |
| src/Nantuc.Hosting.Extension/Bytecode/BytecodeExtension.cs | 85 | BytecodeExtension. | GetUnsafeOpCodes | 13 | 10 | 38 | 3 | 1 | 43.0 |
| src/Nantuc.Hosting.Extension/Emulation/IO/QueuedIOStream.cs | 72 | QueuedIOStream | DrainAsync | 11 | 9 | 30 | 3 | 0 | 45.8 |
| src/Nantuc.Hosting.Extension/Disassembler/StringDisassembler.cs | 29 | StringDisassembler | Disassemble | 11 | 6 | 38 | 3 | 3 | 42.9 |
| src/Nantuc.Hosting.Extension/Debugging/Debugger.cs | 385 | Debugger | GetCallStack | 10 | 9 | 17 | 2 | 1 | 52.7 |
| src/Nantuc.Hosting.Extension/Disassembler/StringDisassembler.cs | 145 | StringDisassembler | FormatDecodedString | 10 | 7 | 8 | 2 | 3 | 61.0 |
| src/Nantuc.Hosting.Extension/Emulation/IO/BulkMemoryDevice.cs | 122 | BulkMemoryDevice | Transfer | 9 | 11 | 45 | 1 | 0 | 41.2 |
| src/Nantuc.Hosting.Extension/Debugging/Debugger.cs | 140 | Debugger | StepOut | 9 | 8 | 13 | 2 | 0 | 56.6 |
| src/Nantuc.Hosting.Extension/Disassembler/NanasmDecompiler.cs | 158 | NanasmDecompiler | AppendDataSection | 9 | 6 | 14 | 3 | 3 | 55.3 |
| src/Nantuc.Hosting.Extension/Disassembler/NanasmDecompiler.cs | 70 | NanasmDecompiler | ValidateResult | 8 | 7 | 17 | 2 | 1 | 52.8 |
| src/Nantuc.Hosting.Extension/Disassembler/Disassembler.cs | 63 | Disassembler | DecodeCode | 8 | 5 | 35 | 3 | 5 | 44.6 |
| src/Nantuc.Hosting.Extension/AsyncDeviceExtensions/AsyncDevice.cs | 217 | AsyncDevice | RunSimulationLoopDebug | 7 | 6 | 14 | 2 | 5 | 56.6 |
| src/Nantuc.Hosting.Extension/Disassembler/Disassembler.cs | 153 | Disassembler | DecodeChunkString | 7 | 6 | 6 | 2 | 3 | 64.1 |
| src/Nantuc.Hosting.Extension/Disassembler/NanasmDecompiler.cs | 97 | NanasmDecompiler | CollectLabelAddresses | 7 | 6 | 13 | 2 | 1 | 56.7 |
| src/Nantuc.Hosting.Extension/Emulation/IO/MemoryArraySelectorDevice.cs | 305 | MemoryArraySelectorDevice | CommitSelection | 7 | 5 | 26 | 2 | 0 | 49.0 |
| src/Nantuc.Hosting.Extension/Emulation/IO/MemoryArraySelectorDevice.cs | 262 | MemoryArraySelectorDevice | WritePort | 6 | 8 | 27 | 2 | 2 | 48.6 |

