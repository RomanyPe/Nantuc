# Code Metrics Report

Path: `tests/Nantuc.VmApplication.Tests/Nantuc.Tests.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 267 |
| C# files | 34 |
| Total lines | 5813 |
| C# classes | 49 |
| C# records | 0 |
| C# enums | 0 |
| Analysed LOC | 1995 |
| Cognitive avg | 0.3 |
| Cognitive median | 0 |
| Cognitive p90 | 1 |
| Cognitive max | 8 |
| Cyclomatic avg | 1.3 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 2 |
| Cyclomatic max | 9 |
| MI avg | 72.1 |
| MI minimum | 42.7 |

Highest risk member: `CompileTestBase.EqualResCompile` (cognitive 8, cyclomatic 6) — `CompileTestBase.cs:63`
Lowest maintainability: `CompileTestBase.RunCompile_WithLibs` (MI 42.7) — `CompileTestBase.cs:120`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 265 |
| Moderate | 6-10 | 2 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 267 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Compiler\CompileTestBase.cs | 63 | CompileTestBase | EqualResCompile | 8 | 6 | 23 | 2 | 2 | 48.1 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Compiler\CompileTestBase.cs | 120 | CompileTestBase | RunCompile_WithLibs | 6 | 9 | 34 | 2 | 3 | 42.7 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\HaltWakeTests.cs | 98 | HaltWakeTests | HALT_SetsSleepingFlagAndDoesNotAdvanceFurther_StepMode | 5 | 5 | 26 | 3 | 0 | 47.5 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Vm\AsyncHaltWakeTests.cs | 106 | AsyncHaltWakeTests | HALT_SetsSleepingFlagAndDoesNotAdvanceFurther_StepMode_Async | 5 | 5 | 26 | 3 | 0 | 47.5 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Compiler\CompileTestBase.cs | 15 | CompileTestBase | RunCompile | 4 | 7 | 28 | 2 | 2 | 45.3 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Kernel\KernelTestHelpers.cs | 37 | KernelTestHelpers | RunToCompletion | 4 | 4 | 5 | 2 | 2 | 69.5 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\HaltWakeTests.cs | 40 | HaltWakeTests | HALT_SetsSleepingFlagAndDoesNotAdvanceFurther_DebugRun | 3 | 4 | 38 | 2 | 0 | 43.0 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Vm\AsyncHaltWakeTests.cs | 45 | AsyncHaltWakeTests | HALT_SetsSleepingFlagAndDoesNotAdvanceFurther_DebugRun_Async | 3 | 4 | 38 | 2 | 0 | 43.1 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Vm\UnsafeOpCodeTests.cs | 64 | UnsafeOpCodeTests | StepDebug_WithAllowUnsafeOpCodesFalse_StopsAtUnsafeOpCode | 3 | 3 | 12 | 2 | 0 | 57.9 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Vm\AsyncVmReuseTests.cs | 81 | AsyncVmReuseTests | MultipleRuns_RestartAfterHalt_RequiresStopAndContinues | 2 | 2 | 38 | 2 | 0 | 43.6 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Vm\SyncVmReuseTests.cs | 79 | SyncVmReuseTests | MultipleRuns_RestartAfterHalt_RequiresStopAndContinues | 2 | 2 | 38 | 2 | 0 | 43.5 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\VMHostTests.cs | 15 | VMHostTests | RunProgramWithIO | 1 | 3 | 14 | 1 | 4 | 54.5 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Compiler\CompileTestBase.cs | 102 | CompileTestBase | RunCompile_Error | 1 | 2 | 10 | 1 | 1 | 60.6 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Kernel\KernelTestHelpers.cs | 111 | ProgramBuilder | PatchUInt64 | 1 | 2 | 3 | 1 | 2 | 75.1 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Kernel\KernelTestHelpers.cs | 118 | ProgramBuilder | Align | 1 | 2 | 3 | 1 | 1 | 78.0 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Kernel\KernelTestHelpers.cs | 127 | ProgramBuilder | EmitUInt64 | 1 | 2 | 2 | 1 | 1 | 80.1 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Kernel\ManagerDevicesTests.cs | 49 | ManagerDevicesTests | TryAddDevice_FullRegistry_ReturnsNotAssignedAndDisposesDevice | 1 | 2 | 8 | 1 | 0 | 61.8 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Kernel\ProcessorTests.cs | 126 | ProcessorTests | Jz_DependsOnZeroFlag | 1 | 2 | 9 | 1 | 3 | 61.1 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\Kernel\ProcessorTests.cs | 144 | ProcessorTests | ConditionalBranches_UseSignedAndUnsignedFlagSemantics | 1 | 2 | 9 | 1 | 4 | 61.2 |
| C:\Users\xity4\source\repos\Nantuc\tests\Nantuc.VmApplication.Tests\LanguageDefinitionDriftTests.cs | 13 | LanguageDefinitionDriftTests | NantucC_KeywordRegex_matches_every_keyword | 1 | 2 | 2 | 1 | 0 | 81.5 |

