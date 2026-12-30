# Code Metrics Report

Path: `src/Nantuc.VmApplication.Extension/Nantuc.VmApplication.Extensions.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 244 |
| C# files | 29 |
| Total lines | 4224 |
| C# classes | 22 |
| C# records | 6 |
| C# enums | 3 |
| Analysed LOC | 1217 |
| Cognitive avg | 1.3 |
| Cognitive median | 0 |
| Cognitive p90 | 4 |
| Cognitive max | 15 |
| Cyclomatic avg | 2.6 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 5 |
| Cyclomatic max | 44 |
| MI avg | 77.6 |
| MI minimum | 37.8 |

Highest risk member: `Debugger.Continue` (cognitive 15, cyclomatic 13) — `Debugger.cs:168`
Lowest maintainability: `NanasmDecompiler.FormatInstruction` (MI 37.8) — `NanasmDecompiler.cs:205`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 227 |
| Moderate | 6-10 | 11 |
| High | 11-20 | 6 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 244 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.VmApplication.Extension/Debugging/Debugger.cs | 168 | Debugger | Continue | 15 | 13 | 22 | 3 | 1 | 49.2 |
| src/Nantuc.VmApplication.Extension/Debugging/Debugger.cs | 104 | Debugger | StepOver | 13 | 13 | 20 | 2 | 0 | 50.3 |
| src/Nantuc.VmApplication.Extension/Host/HostExtensions.cs | 32 | VMHostRunExtensions. | RunAndKeep | 13 | 13 | 34 | 2 | 8 | 41.6 |
| src/Nantuc.VmApplication.Extension/Host/HostExtensions.cs | 129 | VMHostRunExtensions. | AsyncRunAndKeep | 13 | 13 | 34 | 2 | 9 | 41.6 |
| src/Nantuc.VmApplication.Extension/Emulator/IO/QueuedIOStream.cs | 72 | QueuedIOStream | DrainAsync | 11 | 9 | 30 | 3 | 0 | 45.8 |
| src/Nantuc.VmApplication.Extension/Disassembler/StringDisassembler.cs | 29 | StringDisassembler | Disassemble | 11 | 6 | 38 | 3 | 3 | 42.9 |
| src/Nantuc.VmApplication.Extension/Debugging/Debugger.cs | 385 | Debugger | GetCallStack | 10 | 9 | 17 | 2 | 1 | 52.7 |
| src/Nantuc.VmApplication.Extension/Disassembler/StringDisassembler.cs | 145 | StringDisassembler | FormatDecodedString | 10 | 7 | 8 | 2 | 3 | 61.0 |
| src/Nantuc.VmApplication.Extension/Debugging/Debugger.cs | 140 | Debugger | StepOut | 9 | 8 | 13 | 2 | 0 | 56.6 |
| src/Nantuc.VmApplication.Extension/Disassembler/NanasmDecompiler.cs | 177 | NanasmDecompiler | AppendDataSection | 9 | 6 | 14 | 3 | 3 | 55.3 |
| src/Nantuc.VmApplication.Extension/Disassembler/NanasmDecompiler.cs | 70 | NanasmDecompiler | ValidateResult | 8 | 7 | 17 | 2 | 1 | 52.8 |
| src/Nantuc.VmApplication.Extension/Disassembler/Disassembler.cs | 63 | Disassembler | DecodeCode | 8 | 5 | 35 | 3 | 5 | 44.6 |
| src/Nantuc.VmApplication.Extension/AsyncDeviceExtensions/AsyncDevice.cs | 217 | AsyncDevice | RunSimulationLoopDebug | 7 | 6 | 14 | 2 | 5 | 56.6 |
| src/Nantuc.VmApplication.Extension/Disassembler/Disassembler.cs | 153 | Disassembler | DecodeChunkString | 7 | 6 | 6 | 2 | 3 | 64.1 |
| src/Nantuc.VmApplication.Extension/Disassembler/NanasmDecompiler.cs | 97 | NanasmDecompiler | CollectLabelAddresses | 7 | 6 | 13 | 2 | 1 | 56.7 |
| src/Nantuc.VmApplication.Extension/Debugging/Debugger.cs | 418 | Debugger | StepOneOrFinish | 6 | 7 | 14 | 2 | 0 | 55.3 |
| src/Nantuc.VmApplication.Extension/Disassembler/InstructionFormatter.cs | 17 | InstructionFormatter | Format | 6 | 4 | 6 | 2 | 2 | 66.9 |
| src/Nantuc.VmApplication.Extension/AsyncDeviceExtensions/ReusableWakeSignal.cs | 23 | ReusableWakeSignal | WaitAsync | 5 | 6 | 16 | 2 | 2 | 54.5 |
| src/Nantuc.VmApplication.Extension/Emulator/IO/NumericIOStream.cs | 46 | NumericIOStream | EmitByte | 5 | 6 | 20 | 2 | 1 | 52.3 |
| src/Nantuc.VmApplication.Extension/Emulator/IO/SynchronousIOStream.cs | 42 | SynchronousIOStream | EmitByte | 5 | 6 | 21 | 2 | 1 | 51.5 |

