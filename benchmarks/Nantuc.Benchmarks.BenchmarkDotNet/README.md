# Nantuc.Benchmarks.BenchmarkDotNet - README

> A benchmark for the Nantuc virtual machine based on **BenchmarkDotNet**: measures time, stability, and allocations across 28 cases - 14 **Nantuc C** programs and 14 hand-written **Nanasm** programs for the same algorithms (calls, ALU, memory, bitwise operations, multiplication, branching, division, recursion, pointers, structures, sorting).  
> Depends on `[Nantuc.VmApplication.Extensions](../../src/Nantuc.VmApplication.Extension/README.md)` (transitively on `VmApplication`, `Compiler`, `Kernel`).  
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
2. Compiles and loads a program in `GlobalSetup` - **outside the measurement** - using the case's `Language` (`NantucC` or `Nanasm`).
3. For each case in `Cases` (14 C + 14 Asm = 28) executes the `[Benchmark]` method `RunVm`, which runs the VM once (`ctx.Run`) and returns the number of executed steps.
4. Outputs the standard BenchmarkDotNet report (time, allocations, statistics) and saves artifacts to `BenchmarkDotNet.Artifacts/`.

Key roles:
- **`NantucBenchmarks.cs`** - the benchmark class with `[MediumRunJob]`, `[MemoryDiagnoser]`, `[ParamsSource]`, `GlobalSetup`/`GlobalCleanup`, and `[Benchmark] RunVm`.
- **`BenchCase.cs`** - the `record BenchCase(string Name, string ProgramText, SourceLanguage Language = SourceLanguage.NantucC)`; `ToString()` produces the parameter label in the report (`"Call, Lang: NantucC"`).
- **`SourceCasesNantucC.cs`** - texts of 14 Nantuc C programs and the static property `AllCases`.
- **`SourceCasesNanasm.cs`** - the same 14 algorithms in Nanasm and its own `AllCases`; `NantucBenchmarks.Cases` concatenates both lists.
- **`Program.cs`** - entry point: `BenchmarkRunner.Run<NantucBenchmarks>()`.

This module serves as an example of **how to use `VmApplication` together with BenchmarkDotNet**: it does not touch `Kernel` directly, only through `VmHost`/`DeviceContext`, and demonstrates that the public API is sufficient for benchmarking without hacks.

## Local project tree

Namespace - `Nantuc.Benchmarks.BenchmarkDotNet`:

```
Nantuc.Benchmarks.BenchmarkDotNet/
├── Nantuc.Benchmarks.BenchmarkDotNet.csproj  # net10.0, Exe, BenchmarkDotNet 0.15.2, VSDiagnostics
├── Program.cs                                # BenchmarkRunner.Run<NantucBenchmarks>()
├── NantucBenchmarks.cs                       # benchmark class ([MediumRunJob], [MemoryDiagnoser], [ParamsSource])
├── BenchCase.cs                              # record BenchCase(Name, ProgramText, Language)
├── SourceCasesNantucC.cs                     # 14 Nantuc C programs + AllCases
└── SourceCasesNanasm.cs                      # the same 14 algorithms in Nanasm + AllCases
```

Organization notes:
- `BenchCase` now lives in its own file (earlier it was in `NantucBenchmarks.cs`), so the structure matches the manual benchmark.
- `BenchCase` has no `Runs`/`WarmupRuns` fields anymore - BenchmarkDotNet manages iterations itself.
- `SourceCasesNantucC.AllCases` and `SourceCasesNanasm.AllCases` are cached static properties (`{ get; }`), so `Cases` does not allocate a new list on every access.
- The C and Asm halves are **not arithmetically identical**: Nantuc C `int` is 32-bit, while the Nanasm programs use 64-bit registers and `.64` memory accesses. Five pairs compute different results (`Call`, `Math`, `Memory`, `Mul`, `DivMod`); the rest match. See [Special information](#special-information).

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
[MemoryDiagnoser]
public class NantucBenchmarks
{
    [ParamsSource(nameof(Cases))]
    public BenchCase Case { get; set; } = null!;

    public static IEnumerable<BenchCase> Cases =>
        [.. SourceCasesNantucC.AllCases, .. SourceCasesNanasm.AllCases];

    [GlobalSetup]    public void GlobalSetup();
    [GlobalCleanup]  public void GlobalCleanup();

    [Benchmark]
    public long RunVm();
}
```

- `[MediumRunJob]` - the default job: faster than `LongRunJob`, more stable than `ShortRunJob`. For final numbers use `[LongRunJob]`; for a smoke test `[ShortRunJob]` is enough.
- `[MemoryDiagnoser]` - shows managed memory allocations.
- `[ParamsSource]` - BenchmarkDotNet will iterate through all 28 cases (14 C + 14 Asm). The parameter column uses `BenchCase.ToString()`, so rows look like `Call, Lang: NantucC` and `Call_Asm, Lang: Nanasm`.
- `GlobalSetup`:
  - creates a `VmHost` and registers a device;
  - compiles `Case.ProgramText` via `Compile(..., optimize: true, Case.Language)`;
  - throws an `InvalidOperationException` with a list of errors if compilation fails;
  - loads the program via `ctx.TryLoadProgram(res.Program, 0, out error)`.
- `GlobalCleanup` - disposes the `VmHost`.
- `RunVm`:
  - gets the `DeviceContext`;
  - creates `LaunchOptions(ShowTimer: true, OnEnd: res => steps = res.Steps)`;
  - calls `ctx.Run(opt)`;
  - returns `steps` (to prevent JIT from eliminating the call).

### `BenchCase`

```csharp
public record BenchCase(
    string Name,
    string ProgramText,
    SourceLanguage Language = SourceLanguage.NantucC)
{
    public override string ToString() => $"{Name}, Lang: {Language}";
}
```

`Language` is passed to `Project.Compile` and selects the frontend (`NantucC` / `Nanasm`). `ToString()` returns `Name` **and** the language, because the same case name exists twice; this is what BenchmarkDotNet shows in the report as the parameter name. The old `Runs`/`WarmupRuns` fields were removed - BenchmarkDotNet manages iterations itself.

### `SourceCasesNantucC` / `SourceCasesNanasm`

```csharp
internal static class SourceCasesNantucC
{
    public const string callMc = """...""";
    // ... mathMc, aluTput1Mc, aluTput4Mc, aluTputMixedMc,
    //     memoryMc, bitOpsMc, mulMc, branchMc, divModMc,
    //     recursionMc, pointerMc, structMc, sortMc

    public static IEnumerable<BenchCase> AllCases { get; } =
    [
        new BenchCase("Call",         callMc),
        new BenchCase("Math",         mathMc),
        // ...
    ];
}

internal static class SourceCasesNanasm
{
    // the same 14 algorithms in Nanasm
    public static IEnumerable<BenchCase> AllCases { get; } =
    [
        new BenchCase("Call_Asm",         callMc,  SourceLanguage.Nanasm),
        new BenchCase("Math_Asm",         mathMc,  SourceLanguage.Nanasm),
        // ...
    ];
}
```

`NantucBenchmarks.Cases` concatenates the two lists, so the report contains 28 rows.

| Case | What it measures |
|---|---|
| `Call` / `Call_Asm` | Function call `sum(r0, r1)` in a loop (3M iterations) |
| `Math` / `Math_Asm` | `ADD` + `DEC` + `TEST` + `JNZ` (3M iterations) |
| `AluTput1` / `AluTput1_Asm` | 4× `ADD` into one register + loop (800K iterations) |
| `AluTput4` / `AluTput4_Asm` | 4× `ADD` into different registers (IRP) + loop (800K iterations) |
| `AluTputMixed` / `AluTputMixed_Asm` | `ADD`/`SUB`/`AND`/`OR` into different registers (800K iterations) |
| `Memory` / `Memory_Asm` | Filling an `int[25000]` array and summing, 20 repeats |
| `BitOps` / `BitOps_Asm` | `SHR`/`AND`/`OR`/`XOR` (3M iterations) |
| `Mul` / `Mul_Asm` | `MULT_INT` (3M iterations); 32-bit C `int` vs 64-bit Asm register |
| `Branch` / `Branch_Asm` | `if ((r6 & 1) != 0)` - even/odd check (500K iterations) |
| `DivMod` / `DivMod_Asm` | `DIV` + `MOD` (500K iterations) |
| `Recursion` / `Recursion_Asm` | Recursive `down(500)` × 500 calls |
| `Pointer` / `Pointer_Asm` | Pointer arithmetic `*(p + i)` (2000 repeats) |
| `Struct` / `Struct_Asm` | Access to `struct Point` fields in an array (200 repeats) |
| `Sort` / `Sort_Asm` | Bubble sort of `int[200]` (50 repeats) |

## API examples

**Add your own C case:**

```csharp
// in SourceCasesNantucC.cs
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

// in AllCases:
new BenchCase("XorSelf", myCaseMc),
```

**Add the same algorithm in Nanasm:**

```csharp
// in SourceCasesNanasm.cs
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

// in AllCases:
new BenchCase("XorSelf_Asm", myCaseMc, SourceLanguage.Nanasm),
```

**Run only selected cases (via command-line arguments):**

```bash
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

`RunVm` returns `long steps`. BenchmarkDotNet will show this as `Result` (not as the primary metric, but this prevents dead-code elimination). The primary metric is execution time.

## User proximity

**Medium.** This is a tool for VM kernel/compiler authors, not for end users of Nantuc C. BenchmarkDotNet provides ready-made statistics and reports, but requires understanding its model (Job, Warmup, Iteration, Params).

**What you should do:**
- Run in **Release** configuration: `dotnet run -c Release`.
- Choose the measurement mode deliberately: [fresh environment vs real work](#measurement-conditions).
- For precise numbers use `[LongRunJob]`; `[MediumRunJob]` (the default) is a reasonable compromise, `[ShortRunJob]` gives noisy results.
- Use `--filter` to select specific cases: a full 28-case `MediumRunJob` run takes tens of minutes.
- Check artifacts in `BenchmarkDotNet.Artifacts/` (HTML report, CSV, log).
- Remember that `GlobalSetup` is executed **once** per case, while `RunVm` is executed many times; device state is preserved between iterations (see [Special information](#special-information)).

**What you should not do:**
- Compare MIPS between machines - BenchmarkDotNet warns about instability, but core affinity, frequency, JIT, GC, and thermal throttling still affect results.
- Expect the parameter column to show only the case name - it shows `Name, Lang: <Language>`.
- Run all 28 cases with `LongRunJob` "just in case" - it takes hours and produces no extra insight if the machine is unstable.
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

`GlobalSetup` compiles and loads the program **once** per case. Then `RunVm` calls `ctx.Run(opt)` repeatedly on the same `DeviceContext`. This means device memory is **not reset** between iterations. For cases that modify memory (`Memory`, `Pointer`, `Struct`, `Sort`), results may depend on previous runs (e.g., the array is already filled). This corresponds to the behavior of the manual benchmark `Nantuc.Benchmarks` (there too, `RunOnce` was called repeatedly on the same context). If isolation is needed, add state reset at the beginning of the program or use a separate `DeviceContext` per iteration (but this is beyond the scope of `[Benchmark]`).

### `optimize: true` for Nantuc C and Nanasm

`GlobalSetup` calls `Compile(..., optimize: true, Case.Language)`. `Compile` applies **AST optimizations** (`ProjectBuilder.Build` -> `AstOptimizer`), which are real for Nantuc C and a no-op for pure Nanasm (there is no C AST, only assembler text). The **IR optimizer is not applied**: the benchmark uses `Compile` (direct assembler), not `CompileToIR` + `OptimizationIR`. So the numbers are AST-optimized codegen, not the fully optimized pipeline.

### C vs Asm: integer width and overflow

Nantuc C `int` is 32-bit; the Nanasm programs use 64-bit registers and `.64` memory accesses. The algorithms are the same, but the arithmetic width is not, and the difference shows up in every case whose result exceeds 32 bits:

| Case | Nantuc C, 32-bit | Nanasm, 64-bit |
|---|---|---|
| `Call` | -1124226208 | 4500001500000 |
| `Math` | -1124226208 | 4500001500000 |
| `Memory` | 1954782704 | 6249750000 |
| `Mul` | -1395659007 | -3831642937220927743 |
| `DivMod` | -907348932 | 89286964284 |

The other nine pairs agree. Do not read `X` vs `X_Asm` as a pure codegen difference for these five cases; for the rest it is a fair codegen comparison.

### `GC.Collect` in `GlobalSetup`

There is none: `GlobalSetup` compiles, loads the program, and returns. BenchmarkDotNet performs garbage collection between iterations itself, so an explicit `GC.Collect` is not needed here. (The manual benchmark calls `GC.Collect` in `TryPrepare` for the same purpose.)

### `LaunchOptions(ShowTimer: true)`

`ShowTimer: true` enables the internal VM timer and fills `res.Elapsed`/`res.Steps` in `OnEnd`. BenchmarkDotNet measures the time of `RunVm` externally; the internal VM timer is needed only to obtain `Steps`. If you remove `ShowTimer`, `OnEnd` may not receive correct data.

### Artifacts

BenchmarkDotNet saves results to `BenchmarkDotNet.Artifacts/`:
- `results/*.md` - Markdown report;
- `results/*.csv` - CSV with metrics;
- `*.log` - execution log (in the artifacts root);
- `*.html` - HTML report (if exporter is enabled).

### Package `Microsoft.VisualStudio.DiagnosticsHub.BenchmarkDotNetDiagnosers`

Adds diagnostics for Visual Studio. Not required for CI and regular runs; can be removed if you do not use VS diagnostics.

### What this module does not do

- It is not a library - it is an `Exe`.
- It does not publish baseline results to external storage.
- It does not compare Nantuc versions - it only measures the current one.
- It does not test multithreading - all cases are single-threaded, using one `Device` for everything.

## What to fix

In descending order of severity.

1. **Stale comment on the class attribute: `[MediumRunJob]` says "for precise numbers replace with [MediumRunJob]".**  
   File: `NantucBenchmarks.cs`, class attributes.  
   The job is already `MediumRunJob`, so the comment tells the reader to replace it with itself and mentions a "fast run" that no longer exists.  
   Fix: `// MediumRunJob: middle profile between ShortRunJob and LongRunJob. For final numbers use [LongRunJob], for smoke tests [ShortRunJob].`

2. **`_case = Case;` is redundant assignment.**  
   File: `NantucBenchmarks.cs`, `GlobalSetup`: the field `_case` is initialized with the value of the property `Case`, which is accessible anyway.  
   Fix: use `Case` directly in `GlobalSetup` and `RunVm` (or keep the field, but remove the assignment - it adds nothing).

3. **`using Microsoft.VSDiagnostics;` is unused.**  
   File: `NantucBenchmarks.cs`.  
   Fix: remove the `using` if no attributes/classes from this namespace are used (or remove the package, see item 6).

4. **`<Nullable>` and `<ImplicitUsings>` are not enabled in the csproj.**  
   File: `Nantuc.Benchmarks.BenchmarkDotNet.csproj`.  
   The code contains `null!` and nullable annotations, but without `<Nullable>enable</Nullable>` they are not checked. `Program.cs` works only because it has explicit `using` directives. Also, a single target framework is declared with the plural `<TargetFrameworks>`.  
   Fix: add `<Nullable>enable</Nullable>` and `<ImplicitUsings>enable</ImplicitUsings>`; change `<TargetFrameworks>` to `<TargetFramework>`.

5. **`RunVm` returns `long steps`, but BenchmarkDotNet does not use this as a metric.**  
   File: `NantucBenchmarks.cs`, `[Benchmark] RunVm`.  
   The return value prevents dead-code elimination, but `steps` does not appear in the report as a separate metric (only as `Result`). If steps are needed in the report, you can add a `[Benchmark]` method returning `steps` and configure `[BenchmarkCategory]`, or use a `Consumer`.  
   Fix: document that `steps` is only protection against the optimizer; for step analysis, use the manual benchmark or a `[Benchmark]` with return value `steps` and a separate category.

6. **`Microsoft.VisualStudio.DiagnosticsHub.BenchmarkDotNetDiagnosers` is an unnecessary dependency for CI.**  
   File: `Nantuc.Benchmarks.BenchmarkDotNet.csproj`.  
   The package is only needed for diagnostics in Visual Studio.  
   Fix: remove the `PackageReference` if you do not use VS diagnostics (or keep it with a comment).

7. **`optimize: true` is hardcoded, so `optimize: false` cannot be measured.**  
   File: `NantucBenchmarks.cs`, `GlobalSetup` + `BenchCase.cs`.  
   `BenchCase` lets you choose the language but not the optimization mode; the AST optimizer is always on. There is no way to see how much AST optimization contributes.  
   Fix: add an `OptimizeAst` property to `BenchCase` (default `true`) and pass it to `Compile`; optionally add a separate job for the comparison.

8. **C and Asm cases measure different integer widths.**  
   File: `SourceCasesNantucC.cs` (all accumulators are `int`) + `SourceCasesNanasm.cs`.  
   C `int` is 32-bit, the Asm programs keep values in 64-bit registers, so five pairs compute different results (`Call`, `Math`, `Memory`, `Mul`, `DivMod`). The pair is not like-for-like.  
   Fix: either truncate the Asm values to 32 bits (`CASTS`/`CASTZ` to `int`), or use `long` in the C versions - then the pair compares codegen, not width.
