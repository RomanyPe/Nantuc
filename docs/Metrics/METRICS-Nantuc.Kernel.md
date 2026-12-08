# Code Metrics Report

Path: `src/Nantuc.Kernel/Nantuc.Kernel.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 198 |
| C# files | 22 |
| Total lines | 2583 |
| C# classes | 24 |
| C# records | 0 |
| C# enums | 0 |
| Analysed LOC | 907 |
| Cognitive avg | 1.0 |
| Cognitive median | 0 |
| Cognitive p90 | 3 |
| Cognitive max | 9 |
| Cyclomatic avg | 2.3 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 4 |
| Cyclomatic max | 52 |
| MI avg | 77.2 |
| MI minimum | 28.6 |

Highest risk member: `Processor.InstructionBodyLOAD` (cognitive 9, cyclomatic 9) — `Processor.Memory.cs:85`
Lowest maintainability: `Processor.Step` (MI 28.6) — `Processor.Step.cs:9`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 194 |
| Moderate | 6-10 | 4 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 198 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Memory.cs | 85 | Processor | InstructionBodyLOAD | 9 | 9 | 24 | 2 | 3 | 48.4 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Memory.cs | 122 | Processor | InstructionBodySTORE | 9 | 9 | 20 | 2 | 3 | 50.6 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Step.cs | 9 | Processor | Step | 7 | 52 | 66 | 2 | 0 | 28.6 |
| src/Nantuc.Kernel/Managers/ManagerDevices.cs | 166 | ManagerDevices | TryAddDevice | 7 | 8 | 39 | 1 | 4 | 43.5 |
| src/Nantuc.Kernel/DeviceSystem/Device.Execution.cs | 121 | Device | RunSimulationLoopDebug | 5 | 5 | 8 | 2 | 4 | 63.9 |
| src/Nantuc.Kernel/DeviceSystem/Device.Step.cs | 42 | Device | BatchStepDebug | 5 | 5 | 6 | 2 | 2 | 66.4 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Interrupts.cs | 45 | Processor | ProcessSimulationStatusSlow | 5 | 5 | 9 | 2 | 0 | 60.9 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Snapshot.cs | 14 | Processor | CurrentProcessorSnapshot.get | 5 | 5 | 14 | 2 | 0 | 54.9 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Interrupts.cs | 13 | Processor | CommandFetch | 5 | 4 | 6 | 2 | 0 | 68.7 |
| src/Nantuc.Kernel/DeviceSystem/Device.Execution.cs | 20 | Device | Run | 4 | 5 | 11 | 1 | 5 | 59.8 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.ControlFlow.cs | 131 | Processor | InstructionBodyCALL | 4 | 5 | 13 | 1 | 1 | 56.1 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Interrupts.cs | 27 | Processor | ProcessExternalCommandsSlow | 4 | 4 | 7 | 2 | 0 | 65.7 |
| src/Nantuc.Kernel/Managers/ManagerDevices.cs | 272 | ManagerDevices | Dispose | 3 | 5 | 14 | 1 | 0 | 56.7 |
| src/Nantuc.Kernel/Managers/ManagerDevices.cs | 97 | ManagerDevices | FindEntry | 3 | 4 | 2 | 1 | 1 | 79.2 |
| src/Nantuc.Kernel/Managers/ManagerDevices.cs | 254 | ManagerDevices | ChangeSector | 3 | 4 | 8 | 1 | 2 | 63.6 |
| src/Nantuc.Kernel/PortBusSystem/PortBus.cs | 38 | PortBus | PortBus.ctor | 3 | 4 | 11 | 1 | 2 | 59.6 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.ControlFlow.cs | 23 | Processor | InstructionJZ | 3 | 4 | 6 | 1 | 0 | 66.4 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.ControlFlow.cs | 35 | Processor | InstructionJNZ | 3 | 4 | 6 | 1 | 0 | 66.3 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.ControlFlow.cs | 47 | Processor | InstructionJL | 3 | 4 | 7 | 1 | 0 | 63.9 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.ControlFlow.cs | 61 | Processor | InstructionJG | 3 | 4 | 8 | 1 | 0 | 62.3 |

