# Code Metrics Report

Path: `src/Nantuc.Kernel/Nantuc.Kernel.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 223 |
| C# files | 23 |
| Total lines | 2739 |
| C# classes | 24 |
| C# records | 0 |
| C# enums | 0 |
| Analysed LOC | 960 |
| Cognitive avg | 1.0 |
| Cognitive median | 0 |
| Cognitive p90 | 3 |
| Cognitive max | 9 |
| Cyclomatic avg | 2.2 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 4 |
| Cyclomatic max | 49 |
| MI avg | 78.6 |
| MI minimum | 28.4 |

Highest risk member: `Processor.InstructionBodyLOAD` (cognitive 9, cyclomatic 9) — `Processor.Memory.cs:87`
Lowest maintainability: `Processor.Step` (MI 28.4) — `Processor.Step.cs:9`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 217 |
| Moderate | 6-10 | 6 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 223 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Memory.cs | 87 | Processor | InstructionBodyLOAD | 9 | 9 | 24 | 2 | 3 | 48.6 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Memory.cs | 124 | Processor | InstructionBodySTORE | 9 | 9 | 20 | 2 | 3 | 50.8 |
| src/Nantuc.Kernel/DeviceSystem/Device.Execution.cs | 118 | Device | RunSimulationLoopWithLimit | 9 | 6 | 14 | 3 | 1 | 57.2 |
| src/Nantuc.Kernel/ProcessorSystem/Processor.Step.cs | 9 | Processor | Step | 8 | 49 | 72 | 2 | 0 | 28.4 |
| src/Nantuc.Kernel/DeviceSystem/Device.Execution.cs | 93 | Device | RunSimulationLoop | 7 | 5 | 10 | 3 | 0 | 61.6 |
| src/Nantuc.Kernel/Managers/ManagerDevices.cs | 165 | ManagerDevices | TryAddDevice | 6 | 7 | 33 | 1 | 4 | 45.7 |
| src/Nantuc.Kernel/DeviceSystem/Device.Execution.cs | 150 | Device | RunSimulationLoopDebug | 5 | 5 | 8 | 2 | 4 | 64.6 |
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

