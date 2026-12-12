# Code Metrics Report

Path: `src/Nantuc.Kernel/Nantuc.Kernel.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 225 |
| C# files | 23 |
| Total lines | 2692 |
| C# classes | 24 |
| C# records | 0 |
| C# enums | 0 |
| Analysed LOC | 950 |
| Cognitive avg | 0.9 |
| Cognitive median | 0 |
| Cognitive p90 | 3 |
| Cognitive max | 9 |
| Cyclomatic avg | 2.2 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 4 |
| Cyclomatic max | 53 |
| MI avg | 78.7 |
| MI minimum | 27.8 |

Highest risk member: `Processor.InstructionBodyLOAD` (cognitive 9, cyclomatic 9) — `Processor.Memory.cs:85`
Lowest maintainability: `Processor.Step` (MI 27.8) — `Processor.Step.cs:9`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 221 |
| Moderate | 6-10 | 4 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 225 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Memory.cs | 85 | Processor | InstructionBodyLOAD | 9 | 9 | 24 | 2 | 3 | 48.6 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Memory.cs | 122 | Processor | InstructionBodySTORE | 9 | 9 | 20 | 2 | 3 | 50.8 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Step.cs | 9 | Processor | Step | 8 | 53 | 70 | 2 | 0 | 27.8 |
| src/Nantuc.Kernel/Managers/ManagerDevices.cs | 165 | ManagerDevices | TryAddDevice | 6 | 7 | 33 | 1 | 4 | 45.7 |
| src/Nantuc.Kernel/DeviceSystem/Device.Execution.cs | 114 | Device | RunSimulationLoopDebug | 5 | 5 | 8 | 2 | 4 | 64.6 |
| src/Nantuc.Kernel/DeviceSystem/Device.Step.cs | 42 | Device | BatchStepDebug | 5 | 5 | 6 | 2 | 2 | 66.9 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Interrupts.cs | 45 | Processor | ProcessSimulationStatusSlow | 5 | 5 | 9 | 2 | 0 | 61.0 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Snapshot.cs | 14 | Processor | CurrentProcessorSnapshot.get | 5 | 5 | 14 | 2 | 0 | 55.0 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Interrupts.cs | 13 | Processor | CommandFetch | 5 | 4 | 6 | 2 | 0 | 68.7 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.ControlFlow.cs | 131 | Processor | InstructionBodyCALL | 4 | 5 | 13 | 1 | 1 | 56.5 |
| src/Nantuc.Kernel/DeviceSystem/Device.Execution.cs | 18 | Device | Run | 4 | 4 | 10 | 1 | 3 | 61.3 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Interrupts.cs | 27 | Processor | ProcessExternalCommandsSlow | 4 | 4 | 7 | 2 | 0 | 65.7 |
| src/Nantuc.Kernel/Managers/ManagerDevices.cs | 262 | ManagerDevices | Dispose | 3 | 5 | 13 | 1 | 0 | 57.2 |
| src/Nantuc.Kernel/Managers/ManagerDevices.cs | 96 | ManagerDevices | FindEntry | 3 | 4 | 2 | 1 | 1 | 79.2 |
| src/Nantuc.Kernel/Managers/ManagerDevices.cs | 244 | ManagerDevices | ChangeSector | 3 | 4 | 8 | 1 | 2 | 63.6 |
| src/Nantuc.Kernel/PortBusSystem/PortBus.cs | 38 | PortBus | PortBus.ctor | 3 | 4 | 11 | 1 | 2 | 59.6 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.ControlFlow.cs | 23 | Processor | InstructionJZ | 3 | 4 | 6 | 1 | 0 | 66.6 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.ControlFlow.cs | 35 | Processor | InstructionJNZ | 3 | 4 | 6 | 1 | 0 | 66.5 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.ControlFlow.cs | 47 | Processor | InstructionJL | 3 | 4 | 7 | 1 | 0 | 64.2 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.ControlFlow.cs | 61 | Processor | InstructionJG | 3 | 4 | 8 | 1 | 0 | 62.6 |

