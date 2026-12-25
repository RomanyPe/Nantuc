# Code Metrics Report

Path: `src/Nantuc.VmApplication.Extension/Nantuc.VmApplication.Extensions.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 217 |
| C# files | 28 |
| Total lines | 3954 |
| C# classes | 21 |
| C# records | 6 |
| C# enums | 3 |
| Analysed LOC | 1100 |
| Cognitive avg | 1.5 |
| Cognitive median | 0 |
| Cognitive p90 | 4 |
| Cognitive max | 31 |
| Cyclomatic avg | 2.4 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 4 |
| Cyclomatic max | 48 |
| MI avg | 78.7 |
| MI minimum | 28.1 |

Highest risk member: `Disassembler..Disassemble` (cognitive 31, cyclomatic 16) — `Disassembler.cs:12`
Lowest maintainability: `IRLog.FormatAsmItem` (MI 28.1) — `IRLog.cs:21`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 203 |
| Moderate | 6-10 | 5 |
| High | 11-20 | 7 |
| Severe | 21+ | 2 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 217 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.VmApplication.Extension/Disassembler/Disassembler.cs | 12 | Disassembler. | Disassemble | 31 | 16 | 70 | 4 | 1 | 33.4 |
| src/Nantuc.VmApplication.Extension/Disassembler/StringDisassembler.cs | 105 | StringDisassembler | WriteSectionData | 26 | 11 | 21 | 4 | 6 | 48.5 |
| src/Nantuc.VmApplication.Extension/Debugging/Debugger.cs | 168 | Debugger | Continue | 15 | 13 | 22 | 3 | 1 | 49.2 |
| src/Nantuc.VmApplication.Extension/Debugging/Debugger.cs | 104 | Debugger | StepOver | 13 | 13 | 20 | 2 | 0 | 50.3 |
| src/Nantuc.VmApplication.Extension/Host/HostExtensions.cs | 32 | VMHostRunExtensions. | RunAndKeep | 13 | 13 | 34 | 2 | 8 | 41.6 |
| src/Nantuc.VmApplication.Extension/Host/HostExtensions.cs | 129 | VMHostRunExtensions. | AsyncRunAndKeep | 13 | 13 | 34 | 2 | 9 | 41.6 |
| src/Nantuc.VmApplication.Extension/Optimizations/IRLog.cs | 21 | IRLog | FormatAsmItem | 12 | 48 | 80 | 3 | 1 | 28.1 |
| src/Nantuc.VmApplication.Extension/Emulator/IO/QueuedIOStream.cs | 72 | QueuedIOStream | DrainAsync | 11 | 9 | 30 | 3 | 0 | 45.8 |
| src/Nantuc.VmApplication.Extension/Disassembler/StringDisassembler.cs | 29 | StringDisassembler | Disassemble | 11 | 6 | 38 | 3 | 3 | 42.9 |
| src/Nantuc.VmApplication.Extension/Debugging/Debugger.cs | 385 | Debugger | GetCallStack | 10 | 9 | 17 | 2 | 1 | 52.7 |
| src/Nantuc.VmApplication.Extension/Debugging/Debugger.cs | 140 | Debugger | StepOut | 9 | 8 | 13 | 2 | 0 | 56.6 |
| src/Nantuc.VmApplication.Extension/AsyncDeviceExtensions/AsyncDevice.cs | 217 | AsyncDevice | RunSimulationLoopDebug | 7 | 6 | 14 | 2 | 5 | 56.6 |
| src/Nantuc.VmApplication.Extension/Debugging/Debugger.cs | 418 | Debugger | StepOneOrFinish | 6 | 7 | 14 | 2 | 0 | 55.3 |
| src/Nantuc.VmApplication.Extension/Disassembler/InstructionFormatter.cs | 17 | InstructionFormatter | Format | 6 | 4 | 6 | 2 | 2 | 66.9 |
| src/Nantuc.VmApplication.Extension/AsyncDeviceExtensions/ReusableWakeSignal.cs | 23 | ReusableWakeSignal | WaitAsync | 5 | 6 | 16 | 2 | 2 | 54.5 |
| src/Nantuc.VmApplication.Extension/Emulator/IO/NumericIOStream.cs | 46 | NumericIOStream | EmitByte | 5 | 6 | 20 | 2 | 1 | 52.3 |
| src/Nantuc.VmApplication.Extension/Emulator/IO/SynchronousIOStream.cs | 42 | SynchronousIOStream | EmitByte | 5 | 6 | 21 | 2 | 1 | 51.5 |
| src/Nantuc.VmApplication.Extension/AsyncDeviceExtensions/AsyncDevice.cs | 319 | AsyncDevice | BatchStepDebug | 5 | 5 | 6 | 2 | 2 | 66.2 |
| src/Nantuc.VmApplication.Extension/AsyncDeviceExtensions/ReusableWakeSignal.cs | 56 | ReusableWakeSignal | Complete | 5 | 5 | 14 | 2 | 1 | 58.2 |
| src/Nantuc.VmApplication.Extension/AsyncDeviceExtensions/AsyncDevice.cs | 196 | AsyncDevice | RunSimulationLoopWithLimit | 5 | 4 | 11 | 2 | 2 | 60.8 |

