# Nantuc.Benchmarks.BenchmarkDotNet - README

> A benchmark for the Nantuc virtual machine based on **BenchmarkDotNet**: measures execution time and custom VM statistics (steps, MIPS, stability) across 28 cases - 14 **Nantuc C** programs and 14 hand-written **Nanasm** programs for the same algorithms (calls, ALU, memory, bitwise operations, multiplication, branching, division, recursion, pointers, structures, sorting).  
> Depends on `[Nantuc.Benchmarks.Core](../Nantuc.Benchmarks.Core/Nantuc.Benchmarks.Core.csproj)`, which references `[Nantuc.VmApplication.Extensions](../../src/Nantuc.VmApplication.Extension/README.md)`; the case sources and `Stats`/`StatsResult` are shared with `Nantuc.Benchmarks`.  
> [← Root](../../README.md), [VmApplication](../../src/Nantuc.VmApplication/README.md), [Extensions](../../src/Nantuc.VmApplication.Extension/README.md), [Kernel](../../src/Nantuc.Kernel/README.md), [Compiler](../../src/Nantuc.Compiler/README.md)

## Table of Contents
- [About this module](#about-this-module)
- [Local project tree](#local-project-tree)
- [API](#api)
- [API examples](#api-examples)
- [User proximity](#user-proximity)
- [Measurement conditions](#measurement-conditions)
- [Special information](#special-information)
- [What to fix](#what-to-fix)

## About this module

`Nantuc.Benchmarks.BenchmarkDotNet` is not a library, but a **console application** (`<OutputType>Exe</OutputType>`) that uses **BenchmarkDotNet** to measure the performance of the Nantuc virtual machine. It is an alternative to the manual benchmark `[Nantuc.Benchmarks](../Nantuc.Benchmarks/README.md)`: all statistics, warmup, outlier handling, and report generation are delegated to BenchmarkDotNet.

The module:

1. Creates a `VmHost` via `VmHostFactory.CreateDefault` and registers one `Device` (64 MiB RAM) on `sector 0`.
2. Compiles and loads a program in `GlobalSetup` - **outside the measurement** - using the case's `Language` (`NantucC` or `Nanasm`). It also performs one warm-up `ctx.Run` there to record the step count.
3. For each case in `Cases` (14 C + 14 Asm = 28) executes the `[Benchmark]` method `RunVm`, which runs the VM once (`ctx.Run`), records the executed steps in `NantucStatsStore.StepsPerCase`, and returns them.
4. Outputs the standard BenchmarkDotNet report plus custom VM columns, writes `nantuc-vm-stats.txt` via `NantucStatsExporter`, and saves artifacts to `BenchmarkDotNet.Artifacts/`. Allocations are **not** measured by default: `[MemoryDiagnoser]` is no longer applied.

Key roles:
- **`NantucBenchmarks.cs`** - the benchmark class with `[MediumRunJob]`, `[Config(typeof(NantucBenchmarkConfig))]`, `[ParamsSource]`, `GlobalSetup`/`GlobalCleanup`, and `[Benchmark] RunVm`; it also defines `AllCasesNantucC` and `AllCasesNanasm`.
- **`NantucBenchmarkConfig.cs`** - `ManualConfig` that adds `NantucColumnProvider` (custom VM columns) and `NantucStatsExporter`.
- **`NantucColumns.cs`** - custom columns: `Instructions`, `Peak MIPS`, `MIPS trim5%`, `MIPS trim10%`, `Median MIPS`, `ns / insn`, `MIPS CV %`, `JIT impact`.
- **`NantucStats.cs` / `NantucStatsExporter.cs`** - process-local step store (`NantucStatsStore`), helpers for extracting the case name and per-iteration ns/MIPS, and the `nantuc-vm-stats.txt` exporter.
- **`BenchCase.cs`, `SourceCasesNantucC.cs`, `SourceCasesNanasm.cs`, `Stats.cs`, `StatsResult.cs`** - moved to the shared `Nantuc.Benchmarks.Core` project (used by both `Nantuc.Benchmarks` and this module).
- **`Program.cs`** - entry point: `BenchmarkRunner.Run<NantucBenchmarks>()`.

This module serves as an example of **how to use `VmApplication` together with BenchmarkDotNet**: it does not touch `Kernel` directly, only through `VmHost`/`DeviceContext`, and demonstrates that the public API is sufficient for benchmarking without hacks.

## Local project tree

Namespace - `Nantuc.Benchmarks.BenchmarkDotNet`:

```
Nantuc.Benchmarks.BenchmarkDotNet/
├── Nantuc.Benchmarks.BenchmarkDotNet.csproj  # net10.0, Exe, BenchmarkDotNet 0.15.8, VSDiagnostics, ref -> Nantuc.Benchmarks.Core
├── Program.cs                                # BenchmarkRunner.Run<NantucBenchmarks>()
├── NantucBenchmarks.cs                       # benchmark class ([MediumRunJob], [Config(...)], [ParamsSource]), case lists
├── NantucBenchmarkConfig.cs                  # ManualConfig: column provider + exporter
├── NantucColumns.cs                          # 8 custom VM columns
├── NantucStats.cs                            # NantucStatsStore + helpers
└── NantucStatsExporter.cs                    # writes results/nantuc-vm-stats.txt

../Nantuc.Benchmarks.Core/
├── Nantuc.Benchmarks.Core.csproj
├── BenchCase.cs                              # record BenchCase(Name, ProgramText, Runs, WarmupRuns, Language, ExpectedInstructions?)
├── SourceCasesNantucC.cs                     # 14 Nantuc C programs
├── SourceCasesNanasm.cs                      # the same 14 algorithms in Nanasm
├── Stats.cs                                  # statistics helpers
└── StatsResult.cs                            # StatsResult view over a value list
```

Organization notes:
- `BenchCase`, the case sources, `Stats` and `StatsResult` now live in the shared `Nantuc.Benchmarks.Core` project (since 0.36.0), so this module and the manual benchmark use the same sources and statistics code.
- `BenchCase` again has `Runs`/`WarmupRuns` (and an optional `ExpectedInstructions`) because the manual benchmark uses them. This module passes `0, 0` and leaves `ExpectedInstructions` unused; BenchmarkDotNet manages iterations itself.
- `NantucBenchmarks.AllCasesNantucC` and `NantucBenchmarks.AllCasesNanasm` are cached static properties (`{ get; }`); `Cases` concatenates them into a new list on each access.
- The C and Asm halves are **not arithmetically identical**: Nantuc C `int` is 32-bit, while the Nanasm programs use 64-bit registers and `.64` memory accesses. Three pairs compute different results (`Math`, `Mul`, `DivMod`); the rest match. See [Special information](#special-information).

## API

The project is an `Exe` and has no public API. Below is the internal structure, useful for modifications and extensions.

### Entry point

`Program.cs` (top-level statements):

```csharp
using BenchmarkDotNet.Running;
using Nantuc.Benchmarks.BenchmarkDotNet;

_ = BenchmarkRunner.Run<NantucBenchmarks>();
```

### `NantucBenchmarks`

```csharp
[MediumRunJob]                    // fewer iterations than LongRunJob, more than ShortRunJob
[Config(typeof(NantucBenchmarkConfig))]   // custom VM columns + nantuc-vm-stats.txt exporter
public class NantucBenchmarks
{
    public static IEnumerable<BenchCase> AllCasesNantucC { get; } = [ /* 14 C cases */ ];
    public static IEnumerable<BenchCase> AllCasesNanasm { get; } = [ /* 14 Asm cases */ ];

    [ParamsSource(nameof(Cases))]
    public BenchCase Case { get; set; } = null!;

    public static IEnumerable<BenchCase> Cases =>
        [.. AllCasesNantucC, .. AllCasesNanasm];

    [GlobalSetup]    public void GlobalSetup();
    [GlobalCleanup]  public void GlobalCleanup();

    [Benchmark]
    public long RunVm();
}
```

- `[MediumRunJob]` - the default job: faster than `LongRunJob`, more stable than `ShortRunJob`. For final numbers use `[LongRunJob]`; for a smoke test `[ShortRunJob]` is enough.
- `[Config(typeof(NantucBenchmarkConfig))]` - adds the custom VM columns from `NantucColumns.cs` and the `NantucStatsExporter` (`nantuc-vm-stats.txt`).
- `[MemoryDiagnoser]` is **not** applied anymore (it was removed in 0.35.0). The default run reports time statistics and the custom VM columns, but not managed allocations. Add `[MemoryDiagnoser]` back if allocation data is needed.
- `[ParamsSource]` - BenchmarkDotNet will iterate through all 28 cases (14 C + 14 Asm). The parameter is `BenchCase`; it no longer has a custom `ToString()`, so the report uses the record-generated representation of all fields (including the program text). Custom columns extract the short case name with `NantucStatsHelper.ExtractCaseName`.
- `GlobalSetup`:
  - creates a `VmHost` and registers a device;
  - compiles `Case.ProgramText` via `Compile(..., optimize: true, Case.Language)`;
  - throws an `InvalidOperationException` with a list of errors if compilation fails;
  - loads the program via `ctx.TryLoadProgram(res.Program, 0, out error)`;
  - performs one unmeasured warm-up run (`ctx.Run(new LaunchOptions(ShowTimer: true)).Steps`) and stores the step count in `NantucStatsStore.StepsPerCase`.
- `GlobalCleanup` - disposes the `VmHost`.
- `RunVm`:
  - gets the `DeviceContext`;
  - calls `ctx.Run(new LaunchOptions(ShowTimer: true))` and reads `.Steps` from the returned `ProcessorResult` (`Fault`, `Elapsed`, `Steps`);
  - updates `NantucStatsStore.StepsPerCase[_case.Name]` and returns `steps` (this also prevents JIT from eliminating the call).

### `BenchCase`

```csharp
public record BenchCase(
    string Name,
    string ProgramText,
    int Runs,
    int WarmupRuns,
    SourceLanguage Language = SourceLanguage.NantucC,
    long? ExpectedInstructions = null);
```

`BenchCase` lives in `Nantuc.Benchmarks.Core` and has no custom `ToString()`; its record-generated `ToString()` includes all fields. `Language` is passed to `Project.Compile` and selects the frontend (`NantucC` / `Nanasm`). This module passes `Runs = 0`, `WarmupRuns = 0` and leaves `ExpectedInstructions` as `null` - BenchmarkDotNet manages iterations itself, while the manual benchmark uses those fields.

### `SourceCasesNantucC` / `SourceCasesNanasm`

```csharp
public static class SourceCasesNantucC
{
    public const string callMc = """...""";
    // ... mathMc, aluTput1Mc, aluTput4Mc, aluTputMixedMc,
    //     memoryMc, bitOpsMc, mulMc, branchMc, divModMc,
    //     recursionMc, pointerMc, structMc, sortMc
}

public static class SourceCasesNanasm
{
    // the same 14 algorithms in Nanasm (callMc ... sortMc)
}

// NantucBenchmarks.cs
public static IEnumerable<BenchCase> AllCasesNantucC { get; } =
[
    new BenchCase("Call", SourceCasesNantucC.callMc, 0, 0, SourceLanguage.NantucC),
    new BenchCase("Math", SourceCasesNantucC.mathMc, 0, 0, SourceLanguage.NantucC),
    // ...
];

public static IEnumerable<BenchCase> AllCasesNanasm { get; } =
[
    new BenchCase("Call_Asm", SourceCasesNanasm.callMc, 0, 0, SourceLanguage.Nanasm),
    new BenchCase("Math_Asm", SourceCasesNanasm.mathMc, 0, 0, SourceLanguage.Nanasm),
    // ...
];
```

`NantucBenchmarks.Cases` concatenates the two lists, so the report contains 28 rows.

| Case | What it measures |
|---|---|
| `Call` / `Call_Asm` | Function call `sum(r0, r1)` in a loop (50,000 iterations) |
| `Math` / `Math_Asm` | `ADD` + `DEC` + loop branch (80,000 iterations) |
| `AluTput1` / `AluTput1_Asm` | 4× `ADD` into one register + loop (50,000 iterations) |
| `AluTput4` / `AluTput4_Asm` | 4× `ADD` into different registers (IRP) + loop (50,000 iterations) |
| `AluTputMixed` / `AluTputMixed_Asm` | `ADD`/`SUB`/`AND`/`OR` into different registers (50,000 iterations) |
| `Memory` / `Memory_Asm` | Filling an `arr[25000]` and summing, 1 outer pass |
| `BitOps` / `BitOps_Asm` | `SHR`/`AND`/`OR`/`XOR` (50,000 iterations) |
| `Mul` / `Mul_Asm` | `MULT_INT` (80,000 iterations); 32-bit C `int` vs 64-bit Asm register |
| `Branch` / `Branch_Asm` | `if ((r6 & 1) != 0)` - even/odd check (50,000 iterations) |
| `DivMod` / `DivMod_Asm` | `DIV` + `MOD` (30,000 iterations) |
| `Recursion` / `Recursion_Asm` | Recursive `down(500)` × 200 calls |
| `Pointer` / `Pointer_Asm` | Pointer arithmetic `*(p + i)` over `arr[1000]` + 40 summing passes |
| `Struct` / `Struct_Asm` | Access to `struct Point` fields in `pts[1000]` (15 repetitions) |
| `Sort` / `Sort_Asm` | Bubble sort of `int[200]` (2 repetitions) |

## API examples

**Add your own C case:**

```csharp
// in benchmarks/Nantuc.Benchmarks.Core/SourceCasesNantucC.cs
public const string myCaseMc =
"""
int main() {
    int r0 = 0;
    int r6 = 1000000;
    while (r6 != 0) {
        r0 = r0 ^ r0;
        r6 = r6 - 1;
    }
    return r0;
}
""";

// in NantucBenchmarks.cs, inside AllCasesNantucC:
new BenchCase("XorSelf", SourceCasesNantucC.myCaseMc, 0, 0, SourceLanguage.NantucC),
```

**Add the same algorithm in Nanasm:**

```csharp
// in benchmarks/Nantuc.Benchmarks.Core/SourceCasesNanasm.cs
public const string myCaseMc =
"""
main:
    LDI r0, 0
    LDI r6, 1000000
    LDI r2, 0
loop:
    CMP r6, r2
    JZ done
    XOR r0, r0
    DEC r6
    JMP loop
done:
    END
""";

// in NantucBenchmarks.cs, inside AllCasesNanasm:
new BenchCase("XorSelf_Asm", SourceCasesNanasm.myCaseMc, 0, 0, SourceLanguage.Nanasm),
```

**Run only selected cases (via command-line arguments):**

```bash
cd benchmarks/Nantuc.Benchmarks.BenchmarkDotNet
dotnet run -c Release -- --filter *Call* *Memory*
```

`*Call*` matches both `Call` and `Call_Asm`; to run only the Asm half use `--filter *_Asm*`, and to run only C cases list them explicitly (`--filter Call Math`). The exact names are visible in any previous report.

**Replace the job with a more precise one:**

```csharp
// instead of [MediumRunJob]
[SimpleJob(RunStrategy.Throughput, launchCount: 3, warmupCount: 5, iterationCount: 10)]
// or
[LongRunJob]
```

**Run from code (not via `Program.Main`):**

```csharp
using BenchmarkDotNet.Running;
using Nantuc.Benchmarks.BenchmarkDotNet;

var summary = BenchmarkRunner.Run<NantucBenchmarks>();
```

**Get the number of steps in the report:**

`RunVm` returns `long steps` taken from `ProcessorResult.Steps`. BenchmarkDotNet shows it as `Result`, and the custom `Instructions` column and `nantuc-vm-stats.txt` exporter take the same step value from `NantucStatsStore.StepsPerCase`. The primary metric is still execution time.

## User proximity

**Medium.** This is a tool for VM kernel/compiler authors, not for end users of Nantuc C. BenchmarkDotNet provides ready-made statistics and reports, but requires understanding its model (Job, Warmup, Iteration, Params).

**What you should do:**
- Run in **Release** configuration: `dotnet run -c Release`.
- Choose the measurement mode deliberately: [fresh environment vs real work](#measurement-conditions).
- For precise numbers use `[LongRunJob]`; `[MediumRunJob]` (the default) is a reasonable compromise, `[ShortRunJob]` gives noisy results.
- Use `--filter` to select specific cases: a full 28-case `MediumRunJob` run is substantially longer than a single in-process pass.
- Check artifacts in `BenchmarkDotNet.Artifacts/` (HTML/Markdown report, CSV, log, and `results/nantuc-vm-stats.txt` when the step store is populated).
- Remember that `GlobalSetup` is executed **once** per case (including one unmeasured warm-up run), while `RunVm` is executed many times; device state is preserved between iterations (see [Special information](#special-information)).

**What you should not do:**
- Compare MIPS between machines - BenchmarkDotNet warns about instability, but core affinity, frequency, JIT, GC, and thermal throttling still affect results.
- Expect the parameter column to show only the case name - `BenchCase` uses its record-generated `ToString()`, which includes the program text and all fields.
- Run all 28 cases with `LongRunJob` "just in case" - it takes much longer and produces no extra insight if the machine is unstable.
- Run in CI without `--filter` and without time limits.

## Measurement conditions

Numbers only mean something together with the conditions they were taken in. Two modes are used; **never put their results in one table**.

### Fresh (cold) environment - for numbers you can publish

A clean measurement: a fresh OS boot, no interactive user, a cold CPU.

- Reboot the OS and let the machine sit idle for 5-10 minutes: page caches settle, post-boot background work (indexing, updates, telemetry) finishes, and the CPU is at its idle temperature.
- Do not start a browser, IDE, messengers, or anything else that keeps cores busy.
- AC power, "High performance" power plan (`powercfg /setactive SCHEME_MIN` on Windows); turbo boost and thermal throttling are not "preheated".
- Fixed versions: the same Nantuc build, the same .NET runtime, `Release` configuration, the same binary.
- Do not change core affinity or priority for the run.
- Run it once, right after boot - BenchmarkDotNet starts a separate process per case, but the host state (caches, CPU temperature, background load) is still the one left by the boot.

This gives the highest and most reproducible numbers. It is a "lab" figure: a real session will be slower.

### Real work - for the numbers a user actually sees

The benchmark is simply run without tying it to OS state: in the middle of a working day, with the browser and IDE open, on battery, after hours of uptime.

- Run it whenever convenient - no reboot, nothing closed.
- Do not change the power plan, affinity, or priority for the run.
- Record the context: uptime, CPU load, power source, what else is running.
- Compare only within the same machine and session.

These numbers are not reproducible and are lower than in a cold environment; they answer "how fast is it for me right now", not "how fast is Nantuc". BenchmarkDotNet's own warnings (`[Host]`, `Outliers`, `StdDev`) tell you how noisy the session was.

### Rules for both modes

- Never compare cold-environment numbers with real-work numbers, or numbers from different machines: frequency, affinity, JIT, GC, and thermal throttling dominate.
- Warmup is not a substitute for a fresh environment: BenchmarkDotNet removes JIT effects, but not background load or a hot CPU.
- Record the conditions (CPU model, OS, runtime version, power plan, uptime, what was running) next to the results - without them the numbers cannot be compared.

## Special information

### `MediumRunJob` vs `ShortRunJob`/`LongRunJob`

`[MediumRunJob]` (the current default) is the middle profile: more launches and iterations than `Job.ShortRun`, fewer than `Job.LongRun`. `[ShortRunJob]` is faster but has high variance - suitable only to check that the benchmark works. For comparing VM versions use `[MediumRunJob]` or `[LongRunJob]`.

### `GlobalSetup` and device state

`GlobalSetup` compiles and loads the program **once** per case and then performs one unmeasured warm-up `ctx.Run`. After that, `RunVm` calls `ctx.Run(...)` repeatedly on the same `DeviceContext`. This means device memory is **not reset** between iterations, and the warm-up has already modified it. For cases that modify memory (`Memory`, `Pointer`, `Struct`, `Sort`), results may depend on previous runs (e.g., the array is already filled). This corresponds to the behavior of the manual benchmark `Nantuc.Benchmarks` (there too, `RunOnce` is called repeatedly on the same context). If isolation is needed, add state reset at the beginning of the program or use a separate `DeviceContext` per iteration (but this is beyond the scope of `[Benchmark]`).

### `optimize: true` for Nantuc C and Nanasm

`GlobalSetup` calls `Compile(..., optimize: true, Case.Language)`. `ProjectBuilder.Build` passes the C AST to `AstOptimizer.Optimize` only when `optimize` is `true`, and `Compile` does not apply IR optimizations. However, the default `VmCompilerOptimizator` creates an empty `AstOptimizer` with no registered rules, so `optimize: true` is currently effectively a no-op for both Nantuc C and Nanasm. The **IR optimizer is not applied** at all: the benchmark uses `Compile` (direct assembler), not `CompileToIR` + `OptimizationIR`. The measured code is therefore the direct codegen result, not a fully optimized pipeline.

### C vs Asm: integer width and overflow

Nantuc C `int` is 32-bit; the Nanasm programs use 64-bit registers and `.64` memory accesses. The algorithms are the same, but the arithmetic width is not, and the difference shows up in the cases whose accumulator exceeds 32 bits. The values below are arithmetic outcomes calculated from the current sources (not timings, and not values printed by `RunVm`, which returns executed steps):

| Case | Nantuc C, 32-bit | Nanasm, 64-bit |
|---|---|---|
| `Math` | -1094927296 | 3200040000 |
| `Mul` | 3136001 | 7096352834281527809 |
| `DivMod` | 55107704 | 4350075000 |

The other eleven pairs agree. Do not read `X` vs `X_Asm` as a pure codegen difference for these three cases; for the rest it is a fair codegen comparison.

### Custom columns and `nantuc-vm-stats.txt`

`NantucBenchmarkConfig` adds `NantucColumnProvider` (8 columns, always shown) and `NantucStatsExporter`.

| Column | Formula in `NantucColumns.cs` |
|---|---|
| `Instructions` | `StepsOnce` - the step count stored in `NantucStatsStore.StepsPerCase` for the case |
| `Peak MIPS` | `StepsOnce * 1000 / MinElapsedNs` |
| `MIPS trim5%` / `MIPS trim10%` | `StepsOnce * 1000 / TrimmedMeanNs(5% or 10%)` |
| `Median MIPS` | `StepsOnce * 1000 / MedianNs` |
| `ns / insn` | `MeanElapsedNs / StepsOnce` |
| `MIPS CV %` | coefficient of variation of per-iteration MIPS values, times 100 |
| `JIT impact` | `(FirstHalfMeanNs - SecondHalfMeanNs) / SecondHalfMeanNs * 100`; `0` if fewer than 2 samples |

`StepsOnce` is not a separate first-run measurement here: it is the value last written to `NantucStatsStore.StepsPerCase` (by `GlobalSetup`'s warm-up and then by every `RunVm` call). The columns take nanoseconds from `report.GetResultRuns().Nanoseconds`; MIPS is computed as steps * 1000 / ns, and `MIPS CV %` deliberately uses the CV of MIPS values rather than the CV of elapsed time.

`NantucStatsExporter` (`Name = "nantuc-vm-stats.txt"`) writes the same detailed text to both the BenchmarkDotNet log and `Path.Combine(summary.ResultsDirectoryPath, "nantuc-vm-stats.txt")` (normally `BenchmarkDotNet.Artifacts/results/nantuc-vm-stats.txt`). For each case it prints Elapsed (ns) and MIPS statistics - mean, trim 5%/10%, median, min/max, p1/p5/p25/p75/p95/p99, stddev, CV %, IQR, range, geometric mean, skewness, N - plus `Instructions / run`, `Peak MIPS`, `Trim10 MIPS`, `Median MIPS`, `ns / instruction`, and `JIT/warmup impact`. If `NantucStatsStore.StepsPerCase` is empty in the exporting process, the exporter returns without writing a file (see [What to fix](#what-to-fix), item 1).

### `GC.Collect` in `GlobalSetup`

There is none: `GlobalSetup` compiles, loads the program, and returns. BenchmarkDotNet performs garbage collection between iterations itself, so an explicit `GC.Collect` is not needed here. (The manual benchmark calls `GC.Collect` in `TryPrepare` for the same purpose.)

### `LaunchOptions(ShowTimer: true)`

`GlobalSetup` and `RunVm` call `ctx.Run(new LaunchOptions(ShowTimer: true))` and read `.Steps` from the returned `ProcessorResult(Fault, Elapsed, Steps)`. The old `OnEnd` callback no longer exists (removed in 0.36.0). `ShowTimer: true` makes the VM measure `Elapsed`; `Steps` is the processor's step counter reset at each `Run`. BenchmarkDotNet measures wall time externally from its own iteration durations and the custom columns use BDN's `Nanoseconds`, not the VM `Elapsed`. Removing `ShowTimer` would leave `Elapsed` zero while `Steps` is still returned.

### Artifacts

BenchmarkDotNet saves results to `BenchmarkDotNet.Artifacts/`:
- `results/*.md` - Markdown report;
- `results/*.csv` - CSV with metrics;
- `results/*.html` - HTML report;
- `*.log` - execution log (in the artifacts root);
- `results/nantuc-vm-stats.txt` - custom detailed VM statistics (only when the step store in the exporting process is populated).

### Package `Microsoft.VisualStudio.DiagnosticsHub.BenchmarkDotNetDiagnosers`

Still referenced by the csproj, but no code in the project imports `Microsoft.VSDiagnostics` or uses its attributes any more. It is not required for CI and regular runs and can be removed if you do not use VS diagnostics.

### What this module does not do

- It is not a library - it is an `Exe`.
- It does not report managed memory allocations by default - there is no `[MemoryDiagnoser]`.
- It does not publish baseline results to external storage.
- It does not compare Nantuc versions - it only measures the current one.
- It does not test multithreading - all cases are single-threaded, using one `Device` for everything.

## What to fix

In descending order of severity.

1. **Custom columns and exporter depend on a process-local static store.**  
   Files: `NantucStats.cs` (`NantucStatsStore`), `NantucColumns.cs`, `NantucStatsExporter.cs`.  
   Steps are written during `GlobalSetup`/`RunVm` in the benchmark process, while columns and exporters are evaluated from the `Summary` in the BenchmarkDotNet host process. With the default out-of-process toolchain the host's `StepsPerCase` is empty, so the step-based columns return `N/A` and the exporter yields no file. This has not been verified by a run in this checkout.  
   Fix: pass step counts through BenchmarkDotNet result data (a custom metric/diagnoser/consumer) instead of static process state, or use a toolchain where the benchmark and summary live in one process.

2. **`RunVm` writes to the shared step dictionary on every measured call.**  
   File: `NantucBenchmarks.cs`, `[Benchmark] RunVm`: `NantucStatsStore.StepsPerCase[_case.Name] = steps;`.  
   The concurrent-dictionary lookup/write is part of the measured method, and only the last value survives per case.  
   Fix: record the step count once (for example after the `GlobalSetup` warm-up) outside the measured path, or return it without static side effects.

3. **`_case = Case;` is a redundant assignment.**  
   File: `NantucBenchmarks.cs`, `GlobalSetup`: the field `_case` is initialized with the value of the property `Case`, which is accessible anyway.  
   Fix: use `Case` directly in `GlobalSetup` and `RunVm` (or keep the field, but remove the assignment - it adds nothing).

4. **A single target framework is declared with the plural `<TargetFrameworks>`.**  
   File: `Nantuc.Benchmarks.BenchmarkDotNet.csproj` (line 4). `<Nullable>` and `<ImplicitUsings>` are already enabled, but the property is still `<TargetFrameworks>net10.0</TargetFrameworks>`.  
   Fix: replace it with `<TargetFramework>net10.0</TargetFramework>`.

5. **`Microsoft.VisualStudio.DiagnosticsHub.BenchmarkDotNetDiagnosers` is an unused dependency.**  
   File: `Nantuc.Benchmarks.BenchmarkDotNet.csproj`.  
   The package remains referenced, but no `using Microsoft.VSDiagnostics` or diagnostic attribute is used in the code. It is only useful for Visual Studio diagnostics.  
   Fix: remove the `PackageReference` if you do not use VS diagnostics (or keep it with a comment).

6. **`optimize: true` is hardcoded while the AST optimizer has no rules, so optimization contribution cannot be measured.**  
   Files: `NantucBenchmarks.cs`, `GlobalSetup` + `BenchCase.cs` + `src/Nantuc.VmApplication/Project/VmCompilerOptimizator.cs`.  
   `BenchCase` lets you choose the language but not the optimization mode; `Compile` is always called with `optimize: true`. In the default host `AstOptimizer` has an empty rule list, so the flag currently has no effect, and there is no `OptimizeAst` switch to compare modes once rules exist.  
   Fix: register AST rules (if intended) and add an `OptimizeAst` property to `BenchCase` (default `true`) passed to `Compile`; otherwise document that the flag is reserved.

7. **C and Asm cases measure different integer widths.**  
   Files: `benchmarks/Nantuc.Benchmarks.Core/SourceCasesNantucC.cs` (accumulators are `int`) + `SourceCasesNanasm.cs`.  
   C `int` is 32-bit, the Asm programs keep values in 64-bit registers, so three pairs compute different results (`Math`, `Mul`, `DivMod`). The pair is not like-for-like.  
   Fix: either truncate the Asm values to 32 bits (`CASTS`/`CASTZ` to `int`), or use `long` in the C versions - then the pair compares codegen, not width.

8. **`BenchCase` has no concise `ToString()`, and `Cases` allocates a new list on every access.**  
   Files: `benchmarks/Nantuc.Benchmarks.Core/BenchCase.cs`, `NantucBenchmarks.cs`.  
   The record-generated `ToString()` includes the full `ProgramText`, so the BenchmarkDotNet parameter column is very long; `Cases` uses a collection expression that creates a list each time it is read.  
   Fix: override `ToString()` to return a short label such as `$"{Name}, Lang: {Language}"` and cache the combined `Cases` list in a static property.
