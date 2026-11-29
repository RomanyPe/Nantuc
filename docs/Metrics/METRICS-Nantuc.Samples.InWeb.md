# Code Metrics Report

Path: `samples/Nantuc.Samples.InWeb/Nantuc.Samples.InWeb.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 15 |
| C# files | 4 |
| Total lines | 373 |
| C# classes | 3 |
| C# records | 0 |
| C# enums | 0 |
| Analysed LOC | 67 |
| Cognitive avg | 1.1 |
| Cognitive median | 1 |
| Cognitive p90 | 3 |
| Cognitive max | 5 |
| Cyclomatic avg | 3.0 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 7 |
| Cyclomatic max | 9 |
| MI avg | 81.0 |
| MI minimum | 48.1 |

Highest risk member: `SnakeCommander.WritePort` (cognitive 5, cyclomatic 6) — `SnakeCommander.cs:37`
Lowest maintainability: `MonochromeMonitor.WritePort` (MI 48.1) — `MonochromeMonitor.cs:50`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 15 |
| Moderate | 6-10 | 0 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 15 of 15 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\SnakeCommander.cs | 37 | SnakeCommander | WritePort | 5 | 6 | 4 | 2 | 2 | 70.9 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\MonochromeMonitor.cs | 50 | MonochromeMonitor | WritePort | 3 | 9 | 28 | 2 | 2 | 48.1 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\MonochromeMonitor.cs | 29 | MonochromeMonitor | MonochromeMonitor.ctor | 2 | 6 | 6 | 1 | 3 | 65.7 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\MonochromeMonitor.cs | 39 | MonochromeMonitor | ReadPort | 1 | 7 | 8 | 1 | 1 | 63.6 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\SnakeCommander.cs | 30 | SnakeCommander | ReadPort | 1 | 3 | 4 | 1 | 1 | 74.3 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\SnakeCommander.cs | 24 | SnakeCommander | SetInput | 1 | 2 | 1 | 1 | 1 | 90.9 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\SnakeCommander.cs | 26 | SnakeCommander | ConsumeYielded | 1 | 2 | 1 | 1 | 0 | 89.6 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\SnakeCommander.cs | 27 | SnakeCommander | ConsumeGameOver | 1 | 2 | 1 | 1 | 0 | 89.6 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\SnakeCommander.cs | 49 | SnakeCommander | ConsumeTick | 1 | 2 | 3 | 1 | 0 | 79.0 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\MonochromeMonitor.cs | 86 | MonochromeMonitor | WakeProcessor | 0 | 1 | 1 | 0 | 0 | 99.9 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\SnakeCommander.cs | 23 | SnakeCommander | SignalTick | 0 | 1 | 1 | 0 | 0 | 93.5 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\SnakeCommander.cs | 28 | SnakeCommander | Score | 0 | 1 | 1 | 0 | 0 | 97.8 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\SnakeCommander.cs | 47 | SnakeCommander | WakeProcessor | 0 | 1 | 1 | 0 | 0 | 99.9 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Pages\SnakeCommander.cs | 56 | SnakeCommander | ConsumeInput | 0 | 1 | 3 | 0 | 0 | 79.9 |
| C:\Users\xity4\source\repos\Nantuc\samples\Nantuc.Samples.InWeb\Program.cs | 5 | <top-level> | <main> | 0 | 1 | 4 | 0 | 0 | 71.9 |

