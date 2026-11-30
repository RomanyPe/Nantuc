# Code Metrics Report

Path: `src/Nantuc.VmApplication.Extension/Nantuc.VmApplication.Extensions.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 222 |
| C# files | 27 |
| Total lines | 3881 |
| C# classes | 22 |
| C# records | 7 |
| C# enums | 4 |
| Analysed LOC | 1250 |
| Cognitive avg | 1.6 |
| Cognitive median | 0 |
| Cognitive p90 | 5 |
| Cognitive max | 31 |
| Cyclomatic avg | 2.6 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 4 |
| Cyclomatic max | 56 |
| MI avg | 77.3 |
| MI minimum | 27.6 |

Highest risk member: `Disassembler..Disassemble` (cognitive 31, cyclomatic 16) — `Disassembler.cs:12`
Lowest maintainability: `IRLog.FormatAsmItem` (MI 27.6) — `IRLog.cs:21`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 205 |
| Moderate | 6-10 | 6 |
| High | 11-20 | 9 |
| Severe | 21+ | 2 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 222 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Disassembler\Disassembler.cs | 12 | Disassembler. | Disassemble | 31 | 16 | 70 | 4 | 1 | 33.4 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Disassembler\StringDisassembler.cs | 105 | StringDisassembler | WriteSectionData | 26 | 11 | 21 | 4 | 6 | 48.5 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Debugging\Debugger.cs | 168 | Debugger | Continue | 15 | 13 | 22 | 3 | 1 | 49.2 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Debugging\Debugger.cs | 104 | Debugger | StepOver | 13 | 13 | 20 | 2 | 0 | 50.3 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Host\HostExtensions.cs | 32 | VMHostRunExtensions. | RunAndKeep | 13 | 13 | 34 | 2 | 8 | 41.7 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Host\HostExtensions.cs | 129 | VMHostRunExtensions. | AsyncRunAndKeep | 13 | 13 | 34 | 2 | 9 | 41.6 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Bytecode\BytecodeExtension.cs | 18 | BytecodeExtension. | GetOpCodeSafety | 13 | 10 | 32 | 3 | 0 | 45.0 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Bytecode\BytecodeExtension.cs | 83 | BytecodeExtension. | GetUnsafeOpCodes | 13 | 10 | 38 | 3 | 1 | 43.0 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Optimizations\IRLog.cs | 21 | IRLog | FormatAsmItem | 12 | 56 | 73 | 3 | 1 | 27.6 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Emulator\IO\QueuedIOStream.cs | 72 | QueuedIOStream | DrainAsync | 11 | 9 | 30 | 3 | 0 | 45.8 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Disassembler\StringDisassembler.cs | 29 | StringDisassembler | Disassemble | 11 | 6 | 38 | 3 | 3 | 42.9 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Debugging\Debugger.cs | 385 | Debugger | GetCallStack | 10 | 9 | 17 | 2 | 1 | 52.7 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Debugging\Debugger.cs | 140 | Debugger | StepOut | 9 | 8 | 13 | 2 | 0 | 56.6 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\AsyncDeviceExtensions\AsyncDevice.cs | 337 | AsyncDevice | RunSimulationLoopDebug | 7 | 6 | 14 | 2 | 5 | 56.5 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\AsyncDeviceExtensions\AsyncDevice.cs | 38 | AsyncDevice.AsyncDeviceScope | Dispose | 6 | 8 | 13 | 2 | 0 | 57.2 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Debugging\Debugger.cs | 418 | Debugger | StepOneOrFinish | 6 | 7 | 14 | 2 | 0 | 55.3 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Disassembler\InstructionFormatter.cs | 17 | InstructionFormatter | Format | 6 | 4 | 6 | 2 | 2 | 66.9 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\AsyncDeviceExtensions\ReusableWakeSignal.cs | 22 | ReusableWakeSignal | WaitAsync | 5 | 6 | 15 | 2 | 2 | 55.3 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Emulator\IO\NumericIOStream.cs | 46 | NumericIOStream | EmitByte | 5 | 6 | 20 | 2 | 1 | 52.3 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.VmApplication.Extension\Emulator\IO\SynchronousIOStream.cs | 42 | SynchronousIOStream | EmitByte | 5 | 6 | 21 | 2 | 1 | 51.5 |

