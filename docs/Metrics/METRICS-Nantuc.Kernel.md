# Code Metrics Report

Path: `src/Nantuc.Kernel/Nantuc.Kernel.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 194 |
| C# files | 22 |
| Total lines | 2589 |
| C# classes | 24 |
| C# records | 0 |
| C# enums | 0 |
| Analysed LOC | 919 |
| Cognitive avg | 1.1 |
| Cognitive median | 1 |
| Cognitive p90 | 3 |
| Cognitive max | 9 |
| Cyclomatic avg | 2.4 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 4 |
| Cyclomatic max | 52 |
| MI avg | 76.9 |
| MI minimum | 28.4 |

Highest risk member: `Processor.InstructionBodyLOAD` (cognitive 9, cyclomatic 9) — `Processor.Memory.cs:87`
Lowest maintainability: `Processor.Step` (MI 28.4) — `Processor.Step.cs:9`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 190 |
| Moderate | 6-10 | 4 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 194 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.Memory.cs | 87 | Processor | InstructionBodyLOAD | 9 | 9 | 33 | 2 | 3 | 44.9 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.Memory.cs | 134 | Processor | InstructionBodySTORE | 9 | 9 | 29 | 2 | 3 | 46.6 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.Step.cs | 9 | Processor | Step | 7 | 52 | 67 | 2 | 0 | 28.4 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\Managers\ManagerDevices.cs | 166 | ManagerDevices | TryAddDevice | 7 | 8 | 39 | 1 | 4 | 43.5 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\DeviceSystem\Device.Execution.cs | 121 | Device | RunSimulationLoopDebug | 5 | 5 | 8 | 2 | 4 | 63.9 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\DeviceSystem\Device.Step.cs | 42 | Device | BatchStepDebug | 5 | 5 | 6 | 2 | 2 | 66.4 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.Interrupts.cs | 45 | Processor | ProcessSimulationStatusSlow | 5 | 5 | 9 | 2 | 0 | 60.9 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.Snapshot.cs | 14 | Processor | CurrentProcessorSnapshot.get | 5 | 5 | 14 | 2 | 0 | 55.0 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.Interrupts.cs | 13 | Processor | CommandFetch | 5 | 4 | 6 | 2 | 0 | 68.7 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\DeviceSystem\Device.Execution.cs | 20 | Device | Run | 4 | 5 | 11 | 1 | 5 | 59.8 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.ControlFlow.cs | 128 | Processor | InstructionBodyCALL | 4 | 5 | 15 | 1 | 1 | 54.5 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.Interrupts.cs | 27 | Processor | ProcessExternalCommandsSlow | 4 | 4 | 7 | 2 | 0 | 65.7 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\Managers\ManagerDevices.cs | 272 | ManagerDevices | Dispose | 3 | 5 | 14 | 1 | 0 | 56.7 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\Managers\ManagerDevices.cs | 97 | ManagerDevices | FindEntry | 3 | 4 | 2 | 1 | 1 | 79.2 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\Managers\ManagerDevices.cs | 254 | ManagerDevices | ChangeSector | 3 | 4 | 8 | 1 | 2 | 63.6 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\PortBusSystem\PortBus.cs | 38 | PortBus | PortBus.ctor | 3 | 4 | 11 | 1 | 2 | 59.6 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.ControlFlow.cs | 23 | Processor | InstructionJZ | 3 | 4 | 6 | 1 | 0 | 66.4 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.ControlFlow.cs | 35 | Processor | InstructionJNZ | 3 | 4 | 6 | 1 | 0 | 66.3 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.ControlFlow.cs | 47 | Processor | InstructionJL | 3 | 4 | 6 | 1 | 0 | 66.2 |
| C:\Users\xity4\source\repos\Nantuc\src\Nantuc.Kernel\ProcessorSystem\Processor.ControlFlow.cs | 60 | Processor | InstructionJG | 3 | 4 | 7 | 1 | 0 | 64.4 |

