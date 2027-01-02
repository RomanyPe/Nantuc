# Code Metrics Report

Path: `src/Nantuc.Common/Nantuc.Common.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 126 |
| C# files | 18 |
| Total lines | 2143 |
| C# classes | 7 |
| C# records | 3 |
| C# enums | 5 |
| Analysed LOC | 338 |
| Cognitive avg | 0.2 |
| Cognitive median | 0 |
| Cognitive p90 | 1 |
| Cognitive max | 3 |
| Cyclomatic avg | 2.1 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 2 |
| Cyclomatic max | 50 |
| MI avg | 88.9 |
| MI minimum | 32.4 |

Highest risk member: `ProcessorSnapshot.ToString` (cognitive 3, cyclomatic 4) — `ProcessorSnapshot.cs:86`
Lowest maintainability: `OpCodeExtension..AsText` (MI 32.4) — `OpCodeExtension.cs:12`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 126 |
| Moderate | 6-10 | 0 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 126 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Common/ProcessorSnapshot.cs | 86 | ProcessorSnapshot | ToString | 3 | 4 | 37 | 1 | 0 | 44.6 |
| src/Nantuc.Common/InstructionDecoder.cs | 115 | InstructionDecoder | HasNeed64IntData | 2 | 15 | 17 | 1 | 1 | 53.4 |
| src/Nantuc.Common/AlignmentExtensions.cs | 143 | AlignmentExtensions | ThrowIfInvalidAlignment | 2 | 3 | 2 | 1 | 1 | 81.5 |
| src/Nantuc.Common/DevicePortSize.cs | 83 | DevicePortSize | Equals | 2 | 2 | 1 | 0 | 1 | 90.3 |
| src/Nantuc.Common/PortSize.cs | 115 | PortSize | Equals | 2 | 2 | 1 | 0 | 1 | 90.3 |
| src/Nantuc.Common/RamSize.cs | 153 | RamSize | Equals | 2 | 2 | 1 | 0 | 1 | 90.3 |
| src/Nantuc.Common/OpCodeExtension.cs | 12 | OpCodeExtension. | AsText | 1 | 50 | 51 | 1 | 0 | 32.4 |
| src/Nantuc.Common/RegTypeExtension.cs | 28 | RegTypeExtension. | AsText | 1 | 33 | 34 | 1 | 0 | 40.1 |
| src/Nantuc.Common/BiosStatusExtension.cs | 10 | BiosStatusExtension. | AsText | 1 | 14 | 15 | 1 | 0 | 53.5 |
| src/Nantuc.Common/IdStateExtension.cs | 84 | IdStateExtension. | AsText | 1 | 6 | 7 | 1 | 0 | 64.9 |
| src/Nantuc.Common/IdStateExtension.cs | 72 | IdStateExtension. | ToIdState | 1 | 5 | 6 | 1 | 0 | 67.5 |
| src/Nantuc.Common/OpCodeSizeExtension.cs | 11 | OpCodeSizeExtension. | AsText | 1 | 5 | 6 | 1 | 0 | 67.4 |
| src/Nantuc.Common/DevicePortSize.cs | 113 | DevicePortSize | ToString | 1 | 2 | 1 | 1 | 0 | 88.7 |
| src/Nantuc.Common/OpCodeExtension.cs | 11 | OpCodeExtension. | IsDefined | 1 | 2 | 1 | 0 | 0 | 90.3 |
| src/Nantuc.Common/PortSize.cs | 130 | PortSize | ToString | 1 | 2 | 2 | 1 | 0 | 82.1 |
| src/Nantuc.Common/ProcessorSnapshot.cs | 53 | ProcessorSnapshot | GetRegister | 1 | 2 | 1 | 1 | 1 | 88.0 |
| src/Nantuc.Common/ProcessorSnapshot.cs | 58 | ProcessorSnapshot | DataFault | 1 | 2 | 1 | 1 | 0 | 89.1 |
| src/Nantuc.Common/ProcessorSnapshot.cs | 72 | ProcessorSnapshot | GetArr | 1 | 2 | 7 | 1 | 1 | 66.4 |
| src/Nantuc.Common/RamSize.cs | 168 | RamSize | ToString | 1 | 2 | 2 | 1 | 0 | 82.1 |
| src/Nantuc.Common/DevicePortSize.cs | 35 | DevicePortSize | IsValid | 0 | 2 | 1 | 0 | 0 | 90.1 |

