# Nantuc.Benchmarks - README

> Console benchmark for the Nantuc virtual machine: measures MIPS (million instructions per second), stability, JIT/warmup impact, and statistics over a series of runs on typical workloads (memory, ALU, calls, stack, bit operations, multiplication, branches, recursion, pointers, structs, sorting). Each algorithm is measured **twice**: once compiled from **Nantuc C** (`SourceCasesNantucC`) and once as a hand-written **Nanasm** program (`SourceCasesNanasm`) - 28 cases in total.  
> Depends on `[Nantuc.VmApplication.Extensions](../../src/Nantuc.VmApplication.Extension/README.md)` (transitively on `VmApplication`, `Compiler`, `Kernel`).  
> [← Root](../../README.md), [VmApplication](../../src/Nantuc.VmApplication/README.md), [Extensions](../../src/Nantuc.VmApplication.Extension/README.md), [Kernel](../../src/Nantuc.Kernel/README.md), [Compiler](../../src/Nantuc.Compiler/README.md)

## Contents
- [About this module](#about-this-module)
- [Local project tree](#local-project-tree)
- [API](#api)
- [Examples for the API](#examples-for-the-api)
- [Closeness to the user](#closeness-to-the-user)
- [Measurement conditions](#measurement-conditions)
- [Special notes](#special-notes)
- [What to fix](#what-to-fix)

## About this module

`Nantuc.Benchmarks` is not a library but a **console application** (`<OutputType>Exe</OutputType>`) that:

1. Prints a progress bar (`PrintProgress`) and writes a full log to `logs/result_Benchmark_Logs_YYYY-MM-DD_HH-mm-ss.txt`.
2. Creates a `VmHost` via `VmHostFactory.CreateDefault` and registers one `Device` (RAM 64 MiB) at `sector 0`.
3. Runs **28 fixed programs** - 14 **Nantuc C** programs (`SourceCasesNantucC.cs`) and 14 **Nanasm** programs for the same algorithms (`SourceCasesNanasm.cs`), named `<Case>` and `<Case>_Asm`. Each program runs `WarmupRuns=5` + `Runs=20` times.
4. Collects MIPS, elapsed, and steps for each run, and computes statistics (`Stats`/`StatsResult`): mean, median, trimmed mean, percentiles, CV, skewness, JIT impact.
5. Accepts command-line flags: `-r <N>` (runs per case), `-w <N>` (warmup runs per case), and `-d` (append the disassembly of every program to the log).

The module is an example of **how to use `VmApplication` for measurements**: it does not touch `Kernel` directly, only through `VmHost`/`DeviceContext`, and shows that the public API is sufficient for benchmarking without hacks. Comparing the `X` and `X_Asm` pairs shows the price of the **C frontend/codegen** on top of the same VM.

Key roles:
- **`Program.cs`** - entry point + case array (28 entries, C and `_Asm` interleaved) + output formatting.
- **`SourceCasesNantucC.cs`** - 14 Nantuc C programs as `public const string ...Mc` (`callMc`, `mathMc`, `aluTput1Mc`, `aluTput4Mc`, `aluTputMixedMc`, `memoryMc`, `bitOpsMc`, `mulMc`, `branchMc`, `divModMc`, `recursionMc`, `pointerMc`, `structMc`, `sortMc`).
- **`SourceCasesNanasm.cs`** - the same 14 algorithms written by hand in Nanasm (`LDI`/`CMP`/`JZ`/`MOV`/`ADD`/`MULT_INT`/`CALL`/`STORE_IND.64`/...), with the same constants.
- **`BenchRunner`** - runner for one `BenchCase`: preparation (`TryPrepare`), warmup, `RunOnce`, log accumulation, and computation of `PeakMips`/`StepsOnce`/`StepsVariance`.
- **`BenchCase`** - `record` with name, program text, number of runs, warmup runs, `Language` (`NantucC`/`Nanasm`), and an (unused) `ExpectedInstructions`.
- **`Stats`** / **`StatsResult`** - statistics: mean, median, percentiles, IQR, CV, trimmed mean, geometric mean, skewness, half-means.

## Local project tree

Namespace - `Nantuc.Benchmarks` (all files in one folder):

```
Nantuc.Benchmarks/
├── Nantuc.Benchmarks.csproj            # net10.0, Exe, ref -> VmApplication.Extensions
├── Program.cs                          # Main + BenchCase[] array + output/progress
├── SourceCasesNantucC.cs               # all 14 Nantuc C sources (callMc...sortMc)
├── SourceCasesNanasm.cs                # the same 14 algorithms in Nanasm (callMc...sortMc)
├── BenchRunner.cs                      # BenchRunner + ListExtensions.ComputeVariance
├── BenchCase.cs                        # record BenchCase(Name, ProgramText, Runs, WarmupRuns, Language, ExpectedInstructions?)
├── Stats.cs                            # static class Stats
└── StatsResult.cs                      # record struct StatsResult + From(...)
```

Organization notes:
- `BenchRunner.cs` contains both `BenchRunner` and a file-local `ListExtensions` (the `ComputeVariance` extension). This is inconvenient for navigation (grepping `ComputeVariance` leads to a file with a different name).
- `Program.cs` is no longer a "monolith with sources": all sources have been moved to `SourceCasesNantucC.cs`/`SourceCasesNanasm.cs`. What remains is `Main` + `PrintTestHeader` / `PrintProgress` / `AppendStatsExtended` / `AppendIterations`. Further case expansion should be done via a `SourceCases*` constant + an entry in the `cases` array.
- The C and Asm halves are **not arithmetically identical**: Nantuc C `int` is 32-bit (`OpCodeSize.S32`), and the C code stores every intermediate into an `int` variable, while the Nanasm programs keep values in full 64-bit registers and use `.64` memory accesses. Wherever an accumulator exceeds 32 bits, the C result wraps while the Asm result does not: `Call` (-1124226208 vs 4500001500000), `Math` (-1124226208 vs 4500001500000), `Memory` (1954782704 vs 6249750000), `Mul` (-1395659007 vs -3831642937220927743), `DivMod` (-907348932 vs 89286964284). The other nine pairs produce the same result (see [Special notes](#special-notes)).
- `BenchCase.ExpectedInstructions` was never wired up; it is still a placeholder (see [What to fix, item 5](#what-to-fix)).

## API

The project is an `Exe` and has no public API. Below is the internal structure useful for edits and extension.

### Entry point

`Program.Main()` (private static):

1. `ParseArgs(args)` - `-r`, `-w`, `-d`.
2. `VmHostFactory.CreateDefault()` -> `host`.
3. `host.Emulator.RegisterDevice(DeviceSpec.Create(RamSize.MB64, "ConsoleVM"), sector: 0)` -> `deviceId`.
4. `BenchCase[]` array (28 cases: 14 C + 14 Asm, `_runs=20`, `_runsWarmup=5`; Asm entries pass `Language: SourceLanguage.Nanasm`).
5. For each case: `new BenchRunner(host, deviceId, case)`, `TryPrepare()`, warmup, runs, statistics collection; with `-d` the disassembly is appended to the log.
6. `Console.Clear()` (see [What to fix, item 4](#what-to-fix)), `File.WriteAllText` to `logs/`, `Console.WriteLine`, `Console.ReadLine()`.

Command-line flags:

| Flag | Meaning | Default |
|---|---|---|
| `-r <N>` | Runs per case (measured) | `20` |
| `-w <N>` | Warmup runs per case | `5` |
| `-d` | Append the disassembly of every program to the log | off |

The flags affect **all** 28 cases: a default full run is `28 × (5 + 20) = 700` VM launches.

Test programs (`public const string` in `SourceCasesNantucC.cs` / `SourceCasesNanasm.cs`):

| Case (C) | Case (Asm) | What it measures |
|---|---|---|
| `Call` | `Call_Asm` | Function call `sum(r0, r1)` in a loop, 3M iterations |
| `Math` | `Math_Asm` | `ADD` + `DEC` + loop, 3M iterations |
| `AluTput1` | `AluTput1_Asm` | 4× `ADD` into one register (r0), 800K iterations |
| `AluTput4` | `AluTput4_Asm` | 4× `ADD` into different registers (IRP), 800K iterations |
| `AluTputMixed` | `AluTputMixed_Asm` | `ADD`/`SUB`/`AND`/`OR` into different registers, 800K iterations |
| `Memory` | `Memory_Asm` | Filling `arr[25000]` + summation, 20× |
| `BitOps` | `BitOps_Asm` | `SHR`/`AND`/`OR`/`XOR`, 3M iterations |
| `Mul` | `Mul_Asm` | `MUL`, 3M iterations (32-bit C `int` vs 64-bit Asm register) |
| `Branch` | `Branch_Asm` | `if ((r6 & 1) != 0)`, 500K iterations |
| `DivMod` | `DivMod_Asm` | `DIV` + `MOD`, 500K iterations |
| `Recursion` | `Recursion_Asm` | Recursion `down(500)` × 500 times |
| `Pointer` | `Pointer_Asm` | Pointer arithmetic, read/write via `*(p + i)`, 1000 × 2000 |
| `Struct` | `Struct_Asm` | Accessing `struct Point` fields in an array, 1000 × 200 |
| `Sort` | `Sort_Asm` | Bubble sort of `arr[200]`, 50× |

### `BenchRunner`

```csharp
public class BenchRunner(VmHost host, int deviceId, BenchCase benchCase)
{
    public BenchCase Case { get; }
    public IReadOnlyList<double> MipsLogs { get; }
    public IReadOnlyList<double> ElapsedSecondsLog { get; }
    public IReadOnlyList<long> StepsLogs { get; }
    public bool IsPrepared { get; private set; }
    public double PeakMips { get; }        // StepsOnce / Min(Elapsed) / 1e6
    public long   StepsOnce { get; }        // StepsLogs[0]
    public double StepsVariance { get; }    // variance of StepsLogs (extension)
    public CompilationResult? Program { get; private set; }

    public bool TryPrepare();        // Compile(ProgramText, BaseAddressProgram, optimize: true, Case.Language) -> TryLoadProgram
    public void RunOnce();           // Launch(MipsLogs, ElapsedLog, StepsLogs, ctx)
    public void Warmup();            // Launch([], [], [], ctx) - log discarded
    public static void Launch(List<double> mips, List<double> elapsed,
                              List<long> steps, DeviceContext? ctx);
}
```

`TryPrepare` uses `_host.Project.Compile(_case.ProgramText, ProjectBuilder.BaseAddressProgram, optimize: true, _case.Language)`, then `GC.Collect(2, GCCollectionMode.Forced, true)` + `GC.WaitForPendingFinalizers()`. Loading into the device is done via `ctx.TryLoadProgram(res.Program, 0, out string? errorMath)`. The IR/peephole optimizer is **not** applied (see [Special notes](#special-notes)).

`Launch` runs `ctx.Run(new LaunchOptions(ShowTimer: true, OnEnd: ...))`. In `OnEnd`, `Mips = Steps / Elapsed.TotalSeconds / 1e6` is computed and added to three lists.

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

`Language` selects the frontend (`NantucC` or `Nanasm`) and is passed through to `Project.Compile`. `ExpectedInstructions` is **not used** in either `BenchRunner` or `Program.cs`. It is a placeholder for the future (checking actual steps against expected ones). See [What to fix, item 5](#what-to-fix).

### Statistics

```csharp
public static class Stats
{
    public static double Mean(IReadOnlyList<double> v);
    public static double StdDev(IReadOnlyList<double> v);
    public static double Percentile(IReadOnlyList<double> v, double p);
    public static double Median(IReadOnlyList<double> v);
    public static double Min(Max/Sum/Range/IQR)(IReadOnlyList<double> v);
    public static double CV(IReadOnlyList<double> v);                   // StdDev / Mean
    public static double TrimmedMean(IReadOnlyList<double> v, double trimPercent);
    public static double GeometricMean(IReadOnlyList<double> v);
    public static double Skewness(IReadOnlyList<double> v);
    public static double FirstHalfMean(SecondHalfMean)(IReadOnlyList<double> v);
}

public record struct StatsResult(
    double Mean, double Median, double Min, double Max,
    double P1, double P5, double P25, double P75, double P95, double P99,
    double StdDev, double CV, double IQR, double Range,
    double TrimmedMean5, double TrimmedMean10,
    double GeometricMean, double Skewness,
    double FirstHalfMean, double SecondHalfMean, int N)
{
    public static StatsResult From(IReadOnlyList<double> v);
}
```

- `Percentile` - linear interpolation (rank-based, `rank = p/100 * (n-1)`), works for n=1 too (returns the single element).
- `TrimmedMean` - discards `floor(n * trim/100)` from each end; returns `Median` if nothing remains after trimming.
- `GeometricMean` - ignores `x <= 0` (protection against `log(0) = -inf`).
- `Skewness` - sample skewness with the `n / ((n-1)(n-2))` correction.
- `FirstHalfMean`/`SecondHalfMean` - for JIT impact: the difference between the first and second halves of runs.

## Examples for the API

**Add your own C case via `SourceCasesNantucC`:**

```csharp
// SourceCasesNantucC.cs
public const string myNewMc =
"""
int main() {
    int r0 = 0;
    int r1 = 1000000;
    while (r1 != 0) {
        r0 = r0 ^ r0;
        r1 = r1 - 1;
    }
    return r0;
}
""";

// Program.cs, in the cases array:
new BenchCase("XorSelf", SourceCasesNantucC.myNewMc, Runs: _runs, WarmupRuns: _runsWarmup)
```

**Add the same algorithm in Nanasm (the pair turns into `XorSelf` / `XorSelf_Asm`):**

```csharp
// SourceCasesNanasm.cs
public const string myNewMc =
"""
main:
    LDI r0, 0
    LDI r1, 1000000
    LDI r2, 0
loop:
    CMP r1, r2
    JZ done
    MOV r0, r0
    XOR r0, r0
    DEC r1
    JMP loop
done:
    END
""";

// Program.cs, in the cases array:
new BenchCase("XorSelf_Asm", SourceCasesNanasm.myNewMc, Runs: _runs, WarmupRuns: _runsWarmup,
              Language: SourceLanguage.Nanasm)
```

**Use `BenchRunner` in your own code (not through `Program.Main`):**

```csharp
using var host = VmHostFactory.CreateDefault();
int deviceId = host.Emulator.RegisterDevice(
    DeviceSpec.Create(RamSize.MB64, "Bench"), sector: 0);

var runner = new BenchRunner(host, deviceId,
    new BenchCase("MyCase", SourceCasesNantucC.myNewMc, Runs: 10, WarmupRuns: 3));

if (!runner.TryPrepare()) return;

for (int i = 0; i < 3; i++) runner.Warmup();
for (int i = 0; i < 10; i++) runner.RunOnce();

var mips = StatsResult.From(runner.MipsLogs);
Console.WriteLine($"Peak MIPS: {runner.PeakMips:F2}");
Console.WriteLine($"Median MIPS: {mips.Median:F2}");
Console.WriteLine($"Steps once: {runner.StepsOnce:N0}");
```

**Compute statistics without the VM:**

```csharp
var samples = new[] { 100.0, 102.0, 99.0, 101.0, 103.0, 98.0, 500.0 };
var s = StatsResult.From(samples);
Console.WriteLine($"Median={s.Median:F2} Trim10={s.TrimmedMean10:F2} CV={s.CV*100:F2}%");
// Median=101.00 Trim10=101.00 CV=95.11% - the 500 outlier does not affect median/trim
```

**Disassemble the case program:**

```csharp
if (runner.Program is { } comp)
    Console.WriteLine(comp.DisassembleToString());
```

Or run the benchmark with `-d`: the log will then contain the disassembly of all 28 programs.

## Closeness to the user

**Medium.** This is not a library but a "product" - an example of usage and a tool for evaluating VM performance. End users do not need a Nantuc C benchmark; core/compiler authors find it useful for regressions and for the C-vs-Asm comparison.

**What you should do:**
- Choose the measurement mode deliberately: [fresh environment vs real work](#measurement-conditions). A mix of both produces incomparable numbers.
- Run it on an **isolated machine** (or at least without load) - otherwise affinity/priority will not help.
- Remember that a default run is **700 VM launches** (28 cases × 25). For smoke checks shorten it: `-r 3 -w 2`, and use `-d` only when you need disassembly.
- On Linux, `PriorityClass.High` requires `sudo`; otherwise you will get a `[Warning]` and normal priority.
- Read logs from `logs/` - the console may truncate output (`PrintProgress` writes to a single line with `\r`).
- Extend the case set via `BenchCase` + `SourceCasesNantucC`/`SourceCasesNanasm`, not by forking `BenchRunner`.
- To compare "with optimizations vs without", add an `optimize` flag to `BenchCase` and pass it through to `BenchRunner.TryPrepare` instead of the hardcoded `true`.
- When comparing `X` with `X_Asm`, keep in mind the 32-bit (C) vs 64-bit (Asm) integer width - see [Special notes](#special-notes).

**What you should not do:**
- Run the benchmark in CI/headless - `Console.ReadLine()` at the end of `Main` will block the process, and `Console.Clear()` may throw.
- Compare MIPS across machines - core affinity, frequency, JIT, GC, and thermal throttling have a strong impact. Compare only within one session.
- Expect `optimize: true` to be a no-op for Nantuc C: it **does** run AST optimizations; it is a no-op only for pure Nanasm (there is no C AST to optimize).
- Treat `Mul` and `Mul_Asm` as the same arithmetic: the C case wraps at 32 bits, the Asm case at 64.
- Use `PeakMips` as the only metric - it takes `Min(Elapsed)`, which is sensitive to outliers. `TrimmedMean10` from `MipsLogs` is more reliable.

## Measurement conditions

Numbers only mean something together with the conditions they were taken in. Two modes are used; **never put their results in one table**.

### Fresh (cold) environment - for numbers you can publish

A clean measurement: a fresh OS boot, no interactive user, a cold CPU.

- Reboot the OS and let the machine sit idle for 5-10 minutes: page caches settle, post-boot background work (indexing, updates, telemetry) finishes, and the CPU is at its idle temperature.
- Do not start a browser, IDE, messengers, or anything else that keeps cores busy.
- AC power, "High performance" power plan (`powercfg /setactive SCHEME_MIN` on Windows); turbo boost and thermal throttling are not "preheated".
- Fixed versions: the same Nantuc build, the same .NET runtime, `Release` configuration, the same binary.
- Do not change core affinity or priority for the run: the benchmark raises its own priority (on Linux `PriorityClass.High` needs `sudo`).
- Run it once, right after boot - that is also the first run of the binary, so the JIT and the file cache start cold.

This gives the highest and most reproducible MIPS. It is a "lab" figure: a real session will be slower.

### Real work - for the numbers a user actually sees

The benchmark is simply run without tying it to OS state: in the middle of a working day, with the browser and IDE open, on battery, after hours of uptime.

- Run it whenever convenient - no reboot, nothing closed.
- Do not change the power plan, affinity, or priority for the run.
- Record the context: uptime, CPU load, power source, what else is running.
- Compare only within the same machine and session.

These numbers are not reproducible and are lower than in a cold environment; they answer "how fast is it for me right now", not "how fast is Nantuc".

### Rules for both modes

- Never compare cold-environment numbers with real-work numbers, or numbers from different machines: frequency, affinity, JIT, GC, and thermal throttling dominate.
- Warmup is not a substitute for a fresh environment: it removes JIT effects, but not background load or a hot CPU.
- Record the conditions (CPU model, OS, runtime version, power plan, uptime, what was running) next to the results - without them the numbers cannot be compared. `logs/*.txt` contains the stats, but not the machine state.

## Special notes

### `optimize: true`, AST, and IR

`BenchRunner.TryPrepare` calls `_host.Project.Compile(_case.ProgramText, ProjectBuilder.BaseAddressProgram, optimize: true, _case.Language)`. `Compile` applies **AST optimizations** (`ProjectBuilder.Build` -> `AstOptimizer`), which are real for Nantuc C and a no-op for pure Nanasm (the combined C AST is empty, only assembler text is parsed). The **IR optimizer is not applied**: the benchmark uses `Compile` (direct assembler), not `CompileToIR` + `OptimizationIR`, so the numbers reflect AST-optimized codegen, not the fully optimized pipeline.

### C vs Asm: integer width and overflow

Nantuc C `int` is 32-bit. The Nanasm programs use the full 64-bit registers and `.64` memory operations. The algorithms are the same, but the arithmetic width is not. Every C case stores the accumulator in an `int`, so results differ wherever the value exceeds 32 bits:

| Case | Nantuc C (`int`, 32-bit) | Nanasm (`_Asm`, 64-bit) |
|---|---|---|
| `Call` | -1124226208 | 4500001500000 |
| `Math` | -1124226208 | 4500001500000 |
| `Memory` | 1954782704 | 6249750000 |
| `Mul` | -1395659007 | -3831642937220927743 |
| `DivMod` | -907348932 | 89286964284 |

For the other nine cases the values fit in 32 bits and both halves give the same result. Keep the width difference in mind when you compare `X` and `X_Asm`; the pair measures the **C frontend + register allocation overhead**, not two identical instruction streams. The 64-bit `Mul_Asm` result is also what the Python/Ruby emulation produces in [OtherLangs](../OtherLangs/README.md#python-and-ruby-integers-division-and-mul).

### `Stats` - why several metrics

- `Mean` - sensitive to outliers (GC pauses, thermal throttling).
- `Median` - robust, but does not show the "average" scenario.
- `TrimmedMean10` - a compromise: discards 10% from the top and bottom, ignores outliers, and shows a typical value. **The primary metric** for reporting.
- `CV` - coefficient of variation; `CV < 5%` is stable, `CV > 15%` is noisy.
- `Skewness > 0` - right tail (outliers are "slow runs"); `< 0` - left tail.
- `FirstHalfMean`/`SecondHalfMean` - JIT/warmup: if `firstHalf > secondHalf` by 20%+, JIT has not warmed up by the end of warmup and `WarmupRuns` should be increased.

### Output and log format

`Program.cs` uses:
- `PrintProgress` with `\r` and ANSI characters `▓░+✗-` - with redirected output, `Console.IsOutputRedirected` skips the progress bar, but `Console.Clear()` at the end of `Main` does **not** skip it (see [What to fix, item 4](#what-to-fix)).
- `AppendStatsExtended` - all 20 fields of `StatsResult` in the format `\t    name: value`.
- `AppendIterations` - one value per line, format `F4`.
- With `-d`, `DisassembleToString()` output for each program, right after its stats.

Log file: `logs/result_Benchmark_Logs_{yyyy-MM-dd_HH-mm-ss}.txt` in `AppDomain.CurrentDomain.BaseDirectory`. It contains **everything**: progress is console-only, the log has per-iteration times, both stats blocks, the JIT-impact line, and (with `-d`) the full disassembly of each program.

### Platform limitations

- **`Console.ReadLine()`** at the end of `Main` blocks. In CI/headless, the process will hang. See [What to fix, item 4](#what-to-fix).
- `Console.Clear()` throws `IOException` when output is redirected (see [What to fix, item 4](#what-to-fix)).
- On Linux, raising the priority to `High` requires `sudo`.

### What this module does not do

- It is not a library - it is an `Exe`.
- It does not publish results to external storage (BenchmarkDotNet-style baseline) - only `logs/*.txt`.
- It does not compare Nantuc versions with each other - it only measures the current one.
- It does not filter cases: `-r`/`-w`/`-d` are the only flags, all 28 cases always run.
- It does not use `BenchmarkDotNet` - everything is manual so that `LaunchOptions(ShowTimer: true)` can be controlled and there is no dependency on `VmHost` inside a third-party framework.
- It does not test multithreading - all cases are single-threaded, with one `Device` for everything.

## What to fix

In descending order of severity. File/method references.

1. **`BenchRunner.TryPrepare` - `Console.ReadLine()` in failure paths blocks.**  
   File: `BenchRunner.cs`, `TryPrepare`, the `Console.ReadLine()` after a load error.  
   Same risk as in `Main`. In `Program.Main`, failure is handled via `PrintProgress(..., failed: true)` and `continue`, while `BenchRunner` blocks on its own - inconsistent.  
   Fix: remove `Console.ReadLine()` from `TryPrepare`, return `false`, and let the caller decide (handling already exists in `Main`).

2. **`BenchRunner.PeakMips`/`StepsOnce` - uses `StepsLogs[0]`, not the minimum/median.**  
   File: `BenchRunner.cs`, properties `PeakMips` and `StepsOnce`.  
   `StepsOnce = _stepsLogs[0]` - if the first run behaved differently (for example, GC between `TryPrepare` and the first `RunOnce`), the step count may differ from later runs. `PeakMips = StepsOnce / Min(Elapsed)` mixes steps from one run with time from another.  
   Fix: `StepsOnce` -> `_stepsLogs.Min()` (or `Median`), `PeakMips` -> `_stepsLogs.Zip(_elapsedSecondsLogs).Max(p => p.First / p.Second / 1e6)`.

3. **`BenchRunner.Warmup`/`RunOnce` - warmup writes to empty lists.**  
   File: `BenchRunner.cs`, methods `Warmup` and `RunOnce`.  
   `Warmup` calls `Launch([], [], [], ctx)` - `Metric` adds an entry to empty lists that are immediately discarded. Allocation per warmup run (3 lists) is minor but ugly.  
   Fix: `Launch` with `onMetric: null` - do not add if the lists are empty, or provide a separate overload without lists.

4. **`Program.Main` - `Console.Clear()` without `try/catch`, and `Console.ReadLine()` at the end.**  
   File: `Program.cs`, `Main`: `Console.Clear();` after `totalSw.Stop()` and `Console.ReadLine();` at the end.  
   On headless (redirected output, CI, some terminals) `Clear` throws `IOException`; the log is already written at that point, but the process crashes instead of exiting, and `ReadLine` hangs CI.  
   Fix: `try { Console.Clear(); } catch (IOException) { /* ignore */ }` and skip `ReadLine` when `Console.IsInputRedirected`.

5. **`BenchCase.ExpectedInstructions` is not used.**  
   File: `BenchCase.cs` (field) + `Program.cs` (all `new BenchCase(...)` calls omit it) + `BenchRunner` (does not read it).  
   The field exists, but `BenchRunner` does not compare actual `StepsLogs` against expected values. If the VM produces an anomalous step count (for example, due to a bug in `Processor.Step`), the benchmark will not notice - MIPS will be "correct", but steps will not.  
   Fix: in `BenchRunner.RunOnce` after a run: `if (_case.ExpectedInstructions is { } expected && steps[^1] != expected) Console.Error.WriteLine($"Steps mismatch: expected {expected}, got {steps[^1]}");`. Fill in `ExpectedInstructions` for all cases (values can be taken from a reference run).

6. **`Program.cs` - `PrintProgress` for `fail` passes `done=0, phaseTotal=0`.**  
   File: `Program.cs`, `Main`, branch `if (!runner.TryPrepare())`:
   ```csharp
   PrintProgress(testIndex, testTotal, name, "fail", 0, 0,
                 phaseTotal, phaseTotal, globalStep, totalSteps, forceNewLine: true, failed: true);
   ```
   `done=0, phaseTotal=0` - not used in `phaseStr` (`phase == "fail"` -> `$"{phase,-4}"`), but in `testPct = phaseStepsTotal <= 0 ? 1.0 : ...` - `phaseStepsTotal = phaseTotal > 0`, so the percentage is computed as `phaseStep/phaseTotal = 1.0`. Not a bug, but the "0, 0" parameters are misleading - either pass `phaseTotal, phaseTotal` or add a comment.

7. **`Stats.Percentile`/`Median`/`TrimmedMean` - `OrderBy().ToArray()` on every call.**  
   File: `Stats.cs`, methods `Percentile`, `Median`, `TrimmedMean`.  
   `StatsResult.From` calls `Percentile` 10 times, `Median` once, and `TrimmedMean` twice - 13 sorts of the same array in total. For `n=20` this is unnoticeable, but for `n=1000` (if you increase `Runs`) it becomes noticeable.  
   Fix: sort once in `StatsResult.From` and pass a `ReadOnlySpan<double>`/sorted array. Or cache it in a local variable inside `From`.

8. **`BenchRunner.cs` - `ListExtensions` in the same file.**  
   File: `BenchRunner.cs`, `file static class ListExtensions`.  
   `ComputeVariance` is the only extension in the project and sits next to `BenchRunner`. This is inconvenient for navigation.  
   Fix: move it to `Stats.cs` as `public static double Variance(IReadOnlyList<double> v)` and do not make it an extension (an extension on `IReadOnlyList<double>` is questionable practice and conflicts with `System.Linq`).

9. **`Program.cs` - `Console.WriteLine($"Файл результатов...")` with Cyrillic.**  
   File: `Program.cs`, end of `Main`.  
   In a Windows console with code page 866/1251, Cyrillic may appear as garbled characters if `Console.OutputEncoding = Encoding.UTF8` is not set.  
   Fix: set `Console.OutputEncoding = System.Text.Encoding.UTF8;` at the beginning of `Main` (or `Console.OutputEncoding = new UTF8Encoding(false)` for CI).

10. **`BenchRunner.TryPrepare` - `Program = res` before `TryLoadProgram`.**  
    File: `BenchRunner.cs`, `TryPrepare`:
    ```csharp
    var ctx = _host.Emulator.GetDeviceContext(_deviceId)!;
    Program = res;
    if (!ctx.TryLoadProgram(res.Program, 0, out string? errorMath)) { ... return false; }
    ```
    If loading fails, `Program` is already set while `IsPrepared = false`. If the calling code looks at `Program`, it will see a "successful" compilation even though the program was not loaded.  
    Fix: set `Program = res` after successful loading. Or document that `Program` is the compilation result, not the load result.

11. **`BenchRunner.TryPrepare` - hardcoded `optimize: true`, no IR, no way to compare.**  
    File: `BenchRunner.cs`, `TryPrepare` + `BenchCase.cs`.  
    `optimize: true` is hardcoded, and `BenchCase` allows choosing the language but not comparing `optimize: true` with `false`; IR is not called at all (see [Special notes](#special-notes)).  
    Fix: add an `OptimizeAst` flag to `BenchCase` (default `true`) and, optionally, `RunIR` - so that the effect of optimizations can be measured, not just a "raw" run.

12. **No case filter: a full run is 700 VM launches.**  
    File: `Program.cs`, `cases` array + `ParseArgs`.  
    `-r` and `-w` change the run count for all cases at once; there is no way to run only `Call`/`Call_Asm` or only the C half. For iteration this forces waiting for all 28 cases.  
    Fix: add `-c <name[,name]>` (filter by case name, exact or wildcard) and/or `-l c|asm` (language filter), applying them before constructing `runners`.

13. **C and Asm cases measure different integer widths.**  
    File: `SourceCasesNantucC.cs` (all accumulators are `int`) + `SourceCasesNanasm.cs`.  
    C `int` is 32-bit, while the Asm programs keep values in 64-bit registers. Five pairs therefore compute different results (`Call`, `Math`, `Memory`, `Mul`, `DivMod` - see the table in [Special notes](#special-notes)) and are not like-for-like.  
    Fix: either make the Asm cases mask/truncate to 32 bits (`CASTS`/`CASTZ` to `int`), or make the C cases use `long` - then the pair compares codegen, not width.

---
