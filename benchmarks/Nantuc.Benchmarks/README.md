# Nantuc.Benchmarks - README

> Console benchmark for the Nantuc virtual machine: measures MIPS (million instructions per second), stability, JIT/warmup impact, and statistics over a series of runs on typical workloads (memory, ALU, calls, stack, bit operations, multiplication, branches, recursion, pointers, structs, sorting). Each algorithm is measured **twice**: once compiled from **Nantuc C** (`SourceCasesNantucC`) and once as a hand-written **Nanasm** program (`SourceCasesNanasm`) - 28 cases in total.  
> `Nantuc.Benchmarks` references `Nantuc.Benchmarks.Core`, which references `[Nantuc.VmApplication.Extensions](../../src/Nantuc.VmApplication.Extension/README.md)` (transitively on `VmApplication`, `Compiler`, `Kernel`); `Core` is shared with `Nantuc.Benchmarks.BenchmarkDotNet`.  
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

1. Prints per-test reports and a comparative summary, writes the full report to `logs/result_Benchmark_Logs_YYYY-MM-DD_HH-mm-ss.txt`, and with `--csv` writes a per-iteration CSV next to it. Interactive in-process runs also draw a progress bar (`PrintProgress`); `--isolate` prints `[run ]`/`[done]` lines instead.
2. Creates a `VmHost` via `VmHostFactory.CreateDefault` and registers one `Device` (RAM 64 MiB) at `sector 0`; in `--isolate` every child process creates its own host and device for its single case.
3. Runs **28 fixed programs** - 14 **Nantuc C** programs (`SourceCasesNantucC.cs`) and 14 **Nanasm** programs for the same algorithms (`SourceCasesNanasm.cs`), named `<Case>` and `<Case>_Asm`. By default each program runs `WarmupRuns=40` + `Runs=40` times (defaults in `Program`; see the `launchSettings.json` note below).
4. Collects MIPS, elapsed, and steps for each measured run, and computes statistics (`Stats`/`StatsResult`): mean, median, trimmed means, percentiles, CV, skewness, JIT impact; the summary also reports steps, CV, ns/instruction, total/mean/min elapsed and Asm/C ratios.
5. Accepts command-line flags: `-r <N>` (runs per case), `-w <N>` (warmup runs per case), `-d` (append disassembly), `-q`/`-v` (output mode), `--csv`, `--isolate`, `--parallel <N>`, and the internal `--child <Name>`/`--json <path>` pair; see the table below.

The module is an example of **how to use `VmApplication` for measurements**: it does not touch `Kernel` directly, only through `VmHost`/`DeviceContext`, and shows that the public API is sufficient for benchmarking without hacks. Comparing the `X` and `X_Asm` pairs shows the price of the **C frontend/codegen** on top of the same VM.

Key roles:
- **`Program.cs`** - entry point and dispatcher (`RunChildMode` / `RunParentIsolated` / `RunParentInProcess`) + `AllCases(...)` array (28 entries, C and `_Asm` interleaved) + argument parsing + reports, summary and CSV export.
- **`SourceCasesNantucC.cs`** (in `Nantuc.Benchmarks.Core`) - 14 Nantuc C programs as `public const string ...Mc` (`callMc`, `mathMc`, `aluTput1Mc`, `aluTput4Mc`, `aluTputMixedMc`, `memoryMc`, `bitOpsMc`, `mulMc`, `branchMc`, `divModMc`, `recursionMc`, `pointerMc`, `structMc`, `sortMc`).
- **`SourceCasesNanasm.cs`** (in `Nantuc.Benchmarks.Core`) - the same 14 algorithms written by hand in Nanasm (`LDI`/`CMP`/`JZ`/`MOV`/`ADD`/`MULT_INT`/`CALL`/`STORE_IND.64`/...), with the same constants and the same iteration counts as the C half.
- **`BenchRunner`** - runner for one `BenchCase`: preparation (`TryPrepare`), warmup, `RunOnce`, log accumulation, and computation of `PeakMips`/`StepsOnce`/`StepsVariance`.
- **`BenchCase`** (in `Nantuc.Benchmarks.Core`) - `record` with name, program text, number of runs, warmup runs, `Language` (`NantucC`/`Nanasm`), and an (unused) `ExpectedInstructions`.
- **`Stats`** / **`StatsResult`** (in `Nantuc.Benchmarks.Core`) - statistics: mean, median, percentiles, IQR, CV, trimmed means, geometric mean, skewness, half-means; `StatsResult` is a `readonly record struct` wrapper that computes its properties from the stored list on each access.

## Local project tree

The code is split into the CLI project `Nantuc.Benchmarks` and the shared library `Nantuc.Benchmarks.Core` (used by `Nantuc.Benchmarks` and `Nantuc.Benchmarks.BenchmarkDotNet`):

```
benchmarks/
├── Nantuc.Benchmarks/                       # net10.0, Exe; ref -> Nantuc.Benchmarks.Core
│   ├── Nantuc.Benchmarks.csproj
│   ├── Program.cs                           # Main dispatcher + AllCases + args + reports/summary/CSV
│   ├── BenchRunner.cs                       # BenchRunner + ListExtensions.ComputeVariance
│   └── Properties/launchSettings.json       # "Nantuc.Benchmarks" profile: --isolate -q
└── Nantuc.Benchmarks.Core/                  # net10.0 library; ref -> VmApplication.Extensions
    ├── Nantuc.Benchmarks.Core.csproj
    ├── SourceCasesNantucC.cs                # all 14 Nantuc C sources (callMc...sortMc)
    ├── SourceCasesNanasm.cs                 # the same 14 algorithms in Nanasm (callMc...sortMc)
    ├── BenchCase.cs                         # record BenchCase(Name, ProgramText, Runs, WarmupRuns, Language, ExpectedInstructions?)
    ├── Stats.cs                             # static class Stats
    └── StatsResult.cs                       # readonly record struct StatsResult(IReadOnlyList<double> Values)
```

Organization notes:
- Namespaces: `Nantuc.Benchmarks` for `Program`/`BenchRunner`; `Nantuc.Benchmarks.Core` for `BenchCase`, `Stats`, `StatsResult`, `SourceCasesNantucC`, `SourceCasesNanasm`.
- `BenchRunner.cs` contains both `BenchRunner` and a file-local `ListExtensions` (the `ComputeVariance` extension). This is inconvenient for navigation (grepping `ComputeVariance` leads to a file with a different name).
- `Program.cs` is no longer a "monolith with sources": all sources live in `Nantuc.Benchmarks.Core`. What remains are the `Main` dispatcher, `AllCases`, `ParseArgs`, the three run paths, report/summary builders and `SaveAndPrint`. Further case expansion should be done via a `SourceCases*` constant + an entry in `AllCases`.
- The C and Asm halves are **not arithmetically identical**: Nantuc C `int` is 32-bit (`OpCodeSize.S32`), and the C code stores every intermediate into an `int` variable, while the Nanasm programs keep values in full 64-bit registers and use `.64` memory accesses. After the v0.42.2 iteration reductions only **three** pairs overflow 32 bits and differ: `Math`, `Mul` and `DivMod` (values in [Special notes](#special-notes)); the other 11 pairs produce the same result.
- `BenchCase.ExpectedInstructions` was never wired up; it is still a placeholder (see [What to fix, item 3](#what-to-fix)).

## API

The project is an `Exe` and has no public API. Below is the internal structure useful for edits and extension.

### Entry point

`Program.Main(string[] args)` returns `int` and is a dispatcher:

1. `ParseArgs(args)` parses all flags and validates `-r`/`-w`.
2. If `--child <Name>` is given, `RunChildMode()` runs only that case and returns its exit code.
3. Otherwise it builds `AllCases(_runs, _runsWarmup)` (28 cases: 14 C + 14 Asm; Asm entries pass `Language: SourceLanguage.Nanasm`) and calls `RunParentIsolated(cases)` with `--isolate` or `RunParentInProcess(cases)` by default.
4. `RunParentInProcess` creates one `VmHost` via `VmHostFactory.CreateDefault()` and one `Device` (`DeviceSpec.Create(RamSize.MB64, "ConsoleVM")`, `sector: 0`), creates a `BenchRunner` per case, then for each case does `TryPrepare()`, the warmup loop, the measured loop and `AppendBenchReport(...)`; at the end it calls `PrintSummary` and `SaveAndPrint` and returns `0`.
5. `RunParentIsolated` starts one child process **of the same binary** per case (via `MakeChildPsi`, limited by `--parallel`), reads back a `ChildResult` JSON, builds reports in the original case order, prints the summary and calls `SaveAndPrint`; it returns `0` when all children succeeded and `1` otherwise.

`RunChildMode` (`--child <Name> --json <path>`) is the internal child entry point: it requires `--json` (exit code `4` otherwise), looks up the case in `AllCases` (unknown name -> exit code `2`), creates its own `VmHost`/`Device`, runs the same warmup/measured loop, writes `ChildResult` as camelCase JSON (`name`, `isAsm`, `runs`, `warmup`, `stepsOnce`, `elapsedSeconds`, `mips`, `disassembly`; the last is `null` without `-d`) to `--json`, and exits (prepare failure -> exit code `3`). It prints no per-test report, summary or `logs/` files. The parent puts the temporary JSON in `Path.GetTempPath()` and deletes it after reading.

Command-line flags:

| Flag | Meaning | Default |
|---|---|---|
| `-r <N>` | Measured runs per case | `40` |
| `-w <N>` | Warmup runs per case | `40` |
| `-d` | Append `DisassembleToString()` to each case report (suppressed in `-q`; in `--isolate` passed to the child and returned via `ChildResult.Disassembly`) | off |
| `-q` | Quiet: per case only the `Steps`/`MIPS` and `Time` summary lines, no detailed stats, JIT line or disassembly; the summary is still printed | off (`Normal`) |
| `-v` | Verbose: per-iteration elapsed list + full 21-line stats for elapsed and MIPS | off (`Normal`) |
| `--csv` | Also write `test,iter,elapsed_s,mips,steps` CSV next to the text log | off |
| `--isolate` | Run each case in a separate child process of the same binary | off (in-process) |
| `--parallel <N>` | Max concurrent child processes (used only with `--isolate`); values `< 1` are clamped to `1` | `1` |
| `--child <Name>` | Internal: run one case in child mode and write JSON | off |
| `--json <path>` | Internal: path for the child JSON (required with `--child`) | none |

`Normal` is the default when neither `-q` nor `-v` is given; if both are passed, the last one wins. `--parallel` is used only with `--isolate` (otherwise ignored), and `--json` is ignored outside child mode.

Validation and parser details (as implemented): a numeric `-r <= 0` or `-w < 0` prints an error to stderr and exits with code `2`. A missing or non-integer value for `-r`, `-w` or `--parallel` is reported (first "не указано/неверное значение", then "Неизвестный аргумент" through the fallthrough) but **does not** terminate the run: the previous/default value stays in effect. Unknown flags print `Неизвестный аргумент: <arg>` and are otherwise ignored. Missing values for `--child`/`--json` exit with code `2`; `--child` without `--json` exits with code `4`.

The flags affect **all** 28 cases. A default full run is `28 × (40 + 40) = 2240` VM launches; in `--isolate` that is 28 child processes by default (`--parallel 1`), each doing its own 80 launches. Note: the `Nantuc.Benchmarks` profile in `Properties/launchSettings.json` passes `--isolate -q`, which `dotnet run`/Visual Studio use unless you pass `--no-launch-profile` or change the profile; the code defaults in `Program` are in-process `Normal` with `-r 40 -w 40`.

Typical commands (from the repository root; benchmark arguments go after `--`):

```powershell
# dotnet run applies Properties/launchSettings.json -> --isolate -q
dotnet run --project benchmarks/Nantuc.Benchmarks -c Release

# in-process Normal mode
dotnet run --project benchmarks/Nantuc.Benchmarks -c Release --no-launch-profile -- -r 5 -w 5

# isolated with 2 parallel child processes, quiet
dotnet run --project benchmarks/Nantuc.Benchmarks -c Release -- --isolate --parallel 2 -q

# verbose + disassembly + CSV, in-process
dotnet run --project benchmarks/Nantuc.Benchmarks -c Release --no-launch-profile -- -v -d --csv

# internal child mode (one case, JSON only)
dotnet run --project benchmarks/Nantuc.Benchmarks -c Release --no-launch-profile -- --child Call --json out.json -r 2 -w 2
```

Test programs (`public const string` in `SourceCasesNantucC.cs` / `SourceCasesNanasm.cs`):

| Case (C) | Case (Asm) | What it measures |
|---|---|---|
| `Call` | `Call_Asm` | Function call `sum(a, b)` in a loop, 50,000 iterations |
| `Math` | `Math_Asm` | `ADD` + `DEC` + loop, 80,000 iterations |
| `AluTput1` | `AluTput1_Asm` | 4× `ADD` into one register (r0), 50,000 iterations |
| `AluTput4` | `AluTput4_Asm` | 4× `ADD` into different registers (IRP), 50,000 iterations |
| `AluTputMixed` | `AluTputMixed_Asm` | `ADD`/`SUB`/`AND`/`OR` into different registers, 50,000 iterations |
| `Memory` | `Memory_Asm` | Filling `arr[25000]` + summation, 1× |
| `BitOps` | `BitOps_Asm` | `SHR`/`AND`/`OR`/`XOR`, 50,000 iterations |
| `Mul` | `Mul_Asm` | `MUL`, 80,000 iterations (32-bit C `int` vs 64-bit Asm register) |
| `Branch` | `Branch_Asm` | `if ((r6 & 1) != 0)`, 50,000 iterations |
| `DivMod` | `DivMod_Asm` | `DIV` + `MOD`, 30,000 iterations |
| `Recursion` | `Recursion_Asm` | Recursion `down(500)` × 200 times |
| `Pointer` | `Pointer_Asm` | Pointer arithmetic, read/write via `*(p + i)`; `arr[1000]` filled once + 40 summation passes |
| `Struct` | `Struct_Asm` | Accessing `struct Point` fields in an array, `pts[1000]` × 15 |
| `Sort` | `Sort_Asm` | Bubble sort of `arr[200]`, 2× |

### `BenchRunner`

```csharp
public class BenchRunner(VmHost host, int deviceId, BenchCase benchCase)
{
    public BenchCase Case { get; }
    public IReadOnlyList<double> MipsLogs { get; }
    public IReadOnlyList<double> ElapsedSecondsLog { get; }
    public IReadOnlyList<long> StepsLogs { get; }
    public bool IsPrepared { get; private set; }
    public double PeakMips { get; }        // StepsOnce / Min(Elapsed) / 1e6; 0 if no runs
    public long   StepsOnce { get; }        // StepsLogs[0]; 0 if no runs
    public double StepsVariance { get; }    // sample variance of StepsLogs (file-local extension)
    public CompilationResult? Program { get; private set; }

    public bool TryPrepare();        // Compile(ProgramText, BaseAddressProgram, optimize: true, Case.Language) -> TryLoadProgram
    public void RunOnce();           // Launch(MipsLogs, ElapsedSecondsLog, StepsLogs, ctx)
    public void Warmup();            // Launch([], [], [], ctx) - log discarded
    public static void Launch(List<double> mips, List<double> elapsed,
                              List<long> steps, DeviceContext launchMode);
}
```

`TryPrepare` resets `IsPrepared`, calls `_host.Project.Compile(_case.ProgramText, ProjectBuilder.BaseAddressProgram, true, _case.Language)`, prints compile errors to `Console.Error` and returns `false` on failure. On success it loads via `ctx.TryLoadProgram(res.Program, 0, out string? errorMath)` (load errors also go to stderr and return `false`; there is no `Console.ReadLine` anymore), then runs two forced compacting Gen2 collections with LOH compaction (`GCSettings.LargeObjectHeapCompactionMode = CompactOnce`, `WaitForPendingFinalizers` between them). `Program = res` is assigned before loading (see [What to fix, item 8](#what-to-fix)). The IR/peephole optimizer is **not** applied (see [Special notes](#special-notes)).

`Launch` runs `launchMode.Run(new LaunchOptions(ShowTimer: true))` and gets a `ProcessorResult` (`Fault`, `Elapsed`, `Steps`); there is no `OnEnd` callback anymore. `Metric` computes `Mips = Steps / Elapsed.TotalSeconds / 1e6` and appends MIPS, elapsed seconds and steps to the three lists. `Warmup` still passes fresh empty lists.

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

`Language` selects the frontend (`NantucC` or `Nanasm`) and is passed through to `Project.Compile`. `ExpectedInstructions` is **not used** in either `BenchRunner` or `Program.cs`. It is a placeholder for the future (checking actual steps against expected ones). See [What to fix, item 3](#what-to-fix).

### Statistics

```csharp
public static class Stats
{
    public static double Mean(IReadOnlyList<double> v);
    public static double StdDev(IReadOnlyList<double> v);
    public static double Percentile(IReadOnlyList<double> v, double p);
    public static double Median(IReadOnlyList<double> v);
    public static double Min/Max/Sum/Range/IQR(IReadOnlyList<double> v);
    public static double CV(IReadOnlyList<double> v);                   // StdDev / Mean
    public static double TrimmedMean(IReadOnlyList<double> v, double trimPercent);
    public static double GeometricMean(IReadOnlyList<double> v);
    public static double Skewness(IReadOnlyList<double> v);
    public static double FirstHalfMean/SecondHalfMean(IReadOnlyList<double> v);
}

public readonly record struct StatsResult(IReadOnlyList<double> Values)
{
    public static StatsResult From(IReadOnlyList<double> v);   // new(v): stores the list reference, no copy
    public int N { get; }
    // Computed on each access:
    // Mean, Median, Min, Max, P1, P5, P25, P75, P95, P99,
    // StdDev, CV, IQR, Range, TrimmedMean5, TrimmedMean10,
    // GeometricMean, Skewness, FirstHalfMean, SecondHalfMean
}
```

- `StatsResult` is now a `readonly record struct` wrapping `IReadOnlyList<double> Values`. Every property is computed on each access and returns `0` for an empty list; `From` is just `new(v)`, so later changes to the original list affect the result and repeated property reads repeat the sorting/work.
- `Percentile` - linear interpolation (rank-based, `rank = p/100 * (n-1)`), works for n=1 too (returns the single element); an empty list returns 0.
- `TrimmedMean` - discards `floor(n * trim/100)` from each end; for `trimPercent <= 0` returns `Mean`, for `>= 50` or if nothing remains after trimming returns `Median`.
- `GeometricMean` - ignores `x <= 0` (protection against `log(0) = -inf`).
- `Skewness` - sample skewness with the `n / ((n-1)(n-2))` correction; 0 for `n < 3` or zero stddev.
- `FirstHalfMean`/`SecondHalfMean` - for JIT impact: means of the first and last `n/2` runs (`n = count`; the middle run is ignored for odd counts). The report computes `JIT impact = (FirstHalfMean - SecondHalfMean) / SecondHalfMean * 100` on elapsed seconds, with 0 when `SecondHalfMean == 0`.

## Examples for the API

**Add your own C case via `SourceCasesNantucC`:**

```csharp
// benchmarks/Nantuc.Benchmarks.Core/SourceCasesNantucC.cs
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

// Program.cs, in AllCases(int runs, int warmup):
new BenchCase("XorSelf", SourceCasesNantucC.myNewMc, runs, warmup)
```

**Add the same algorithm in Nanasm (the pair turns into `XorSelf` / `XorSelf_Asm`):**

```csharp
// benchmarks/Nantuc.Benchmarks.Core/SourceCasesNanasm.cs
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

// Program.cs, in AllCases(int runs, int warmup):
new BenchCase("XorSelf_Asm", SourceCasesNanasm.myNewMc, runs, warmup,
              Language: SourceLanguage.Nanasm)
```

**Use `BenchRunner` in your own code (not through `Program.Main`):**

```csharp
using Nantuc.Benchmarks;
using Nantuc.Benchmarks.Core;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Emulator;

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
// Median=101.00 Trim10=157.57 CV=95.83% - at N=7 trim10 discards nothing (floor(7*0.1)=0), so the outlier stays; median is robust
```

**Disassemble the case program:**

```csharp
if (runner.Program is { } comp)
    Console.WriteLine(comp.DisassembleToString());
```

Or run the benchmark with `-d` in `Normal`/`Verbose` mode (not `-q`): the log will then contain the disassembly of all successfully prepared programs; in `--isolate` it is passed back through `ChildResult.Disassembly`.

## Closeness to the user

**Medium.** This is not a library but a "product" - an example of usage and a tool for evaluating VM performance. End users do not need a Nantuc C benchmark; core/compiler authors find it useful for regressions and for the C-vs-Asm comparison.

**What you should do:**
- Choose the measurement mode and execution mode deliberately: [fresh environment vs real work](#measurement-conditions), and in-process vs `--isolate` (and `--parallel N`). A mix of them produces incomparable numbers.
- Run it on an **isolated machine** (or at least without load) - otherwise affinity/priority will not help.
- Remember that a default run is **2240 VM launches** (28 cases × (40 + 40)). For smoke checks shorten it: `-r 3 -w 2` (and add `-q` for less output); use `-d` only when you need disassembly.
- Read the full report from `logs/` - the interactive progress line is truncated to the console width and overwritten with `\r`; the final report is also printed in full.
- Extend the case set via `BenchCase` + `SourceCasesNantucC`/`SourceCasesNanasm` (in `Nantuc.Benchmarks.Core`) + an entry in `AllCases`, not by forking `BenchRunner`.
- If real optimization rules are added later, expose `optimize` through `BenchCase` and pass it through to `BenchRunner.TryPrepare` instead of the hardcoded `true`; currently the rule lists are empty, so there is nothing to compare.
- When comparing `X` with `X_Asm`, keep in mind the 32-bit (C) vs 64-bit (Asm) integer width - see [Special notes](#special-notes).

**What you should not do:**
- Expect `--isolate` to eliminate JIT tiering inside a case, or expect its absolute numbers to match in-process / `--parallel 1` runs: process isolation separates cases from each other; warmup is still required, and parallel children compete for CPU cores.
- Compare MIPS across machines - core affinity, frequency, JIT, GC, and thermal throttling have a strong impact. Compare only within one session.
- Expect `optimize: true` to change the numbers: the optimizer rule lists are currently empty, so it is a no-op for both Nantuc C and pure Nanasm; the IR optimizer is not part of the `Compile` path at all.
- Treat `Math`/`Math_Asm`, `Mul`/`Mul_Asm` and `DivMod`/`DivMod_Asm` as the same arithmetic: the C case wraps at 32 bits, the Asm case at 64.
- Use `PeakMips` as the only metric - it takes `Min(Elapsed)`, which is sensitive to outliers. `TrimmedMean10` from `MipsLogs` is more reliable.

## Measurement conditions

Numbers only mean something together with the conditions they were taken in. Two modes are used; **never put their results in one table**. By default in `Program` one run is 2240 VM launches (`28 × (40 + 40)`), `-d` is off, output mode is `Normal`, and results go to `logs/`; remember that the `launchSettings.json` profile passes `--isolate -q` to `dotnet run`/IDE (see above).

### Fresh (cold) environment - for numbers you can publish

A clean measurement: a fresh OS boot, no interactive user, a cold CPU.

- Reboot the OS and let the machine sit idle for 5-10 minutes: page caches settle, post-boot background work (indexing, updates, telemetry) finishes, and the CPU is at its idle temperature.
- Do not start a browser, IDE, messengers, or anything else that keeps cores busy.
- AC power, "High performance" power plan (`powercfg /setactive SCHEME_MIN` on Windows); turbo boost and thermal throttling are not "preheated".
- Fixed versions: the same Nantuc build, the same .NET runtime, `Release` configuration, the same binary.
- Do not change core affinity or priority for the run: the benchmark does not change them itself.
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
- Execution mode is part of the conditions: in-process shares one `VmHost`/`Device` and JIT/GC effects between cases; `--isolate` gives each case a new process (removes cross-case influence, adds process-startup overhead to wall time, does not remove JIT tiering inside a case); `--parallel N` makes children compete for cores, so absolute MIPS are lower than with `--parallel 1`. Do not compare numbers across these modes or parallelism settings.
- Record the conditions (CPU model, OS, runtime version, power plan, uptime, what was running) next to the results - without them the numbers cannot be compared. `logs/*.txt` contains the stats, but not the machine state.

## Special notes

### `optimize: true`, AST, and IR

`BenchRunner.TryPrepare` calls `_host.Project.Compile(_case.ProgramText, ProjectBuilder.BaseAddressProgram, optimize: true, _case.Language)`. `Compile` goes through `ProjectBuilder.Build` and, when `optimize` is true, calls `AstOptimizer.Optimize(combinedAst)`. However, the default `VmCompilerOptimizator` creates `AstOptimizer` and `IROptimizer` with empty rule lists (no optimization rules are registered in the repo), so currently the flag has no effect for either Nantuc C or pure Nanasm. **The IR optimizer is not applied**: the benchmark uses `Compile` (direct assembler), not `CompileToIR` + `IROptimizer`, so the numbers are codegen without additional optimizations; `optimize` is a hook for future rules.

### C vs Asm: integer width and overflow

Nantuc C `int` is 32-bit. The Nanasm programs use the full 64-bit registers and `.64` memory operations. The algorithms are the same, but the arithmetic width is not. Every C case stores the accumulator in an `int`, so results differ where the 64-bit value does not fit into 32 bits:

| Case | Nantuc C (`int`, 32-bit) | Nanasm (`_Asm`, 64-bit) |
|---|---|---|
| `Math` | -1094927296 | 3200040000 |
| `Mul` | 3136001 | 7096352834281527809 |
| `DivMod` | 55107704 | 4350075000 |

For the other 11 cases the values fit in 32 bits and both halves give the same result (`Call` = 1250025000, `Memory` = 312487500, etc.). Keep the width difference in mind when you compare `X` and `X_Asm`; the pair measures the **C frontend + register allocation overhead**, not two identical instruction streams. The same 64-bit wrapping model is used by the Python/Ruby emulation in [OtherLangs](../OtherLangs/README.md#python-and-ruby-integers-division-and-mul).

### `Stats` - why several metrics

- `Mean` - sensitive to outliers (GC pauses, thermal throttling).
- `Median` - robust, but does not show the "average" scenario.
- `TrimmedMean10` - a compromise: discards 10% from the top and bottom, ignores outliers, and shows a typical value. **The primary metric** for reporting.
- `CV` - coefficient of variation; `CV < 5%` is stable, `CV > 15%` is noisy.
- `Skewness > 0` - right tail (outliers are "slow runs"); `< 0` - left tail.
- `FirstHalfMean`/`SecondHalfMean` - JIT/warmup: if `firstHalf > secondHalf` by 20%+, JIT has not warmed up by the end of warmup and `WarmupRuns` should be increased.

### Output and log format

`Program.cs` builds the per-test reports (`AppendBenchReport`), the summary (`PrintSummary`) and then calls `SaveAndPrint`, which prints the report to the console, saves the text log and optionally writes CSV.

Per-test report (always printed, in every mode):
- `Test '<name>':`
- `Steps=... MIPS peak=... trim10=... CV=...% ns/i=...` - `StepsOnce`; `trim10` is `TrimmedMean10` of MIPS; `CV` is CV of MIPS in percent; `ns/i = Min(elapsed)*1e9 / max(1, StepsOnce)`.
- `Time total=... mean=... min=... max=...` - sum, mean, min and max of `ElapsedSecondsLog`.

Then, depending on the mode:
- `-q` (Quiet): stops after those lines - no stats blocks, no `JIT impact`, no disassembly. The summary is still printed.
- default (`Normal`): `AppendStatsCompact` for elapsed and then for MIPS - one line each: `mean= median= min= max= trim10= CV= N=` (F4, CV F2%); then `JIT impact: ...% (firstHalf=..., secondHalf=...)`.
- `-v` (Verbose): `Elapsed (s) per iteration:` with `AppendIterations` lines `[001] <F4>`; `Elapsed stats (s):` and `MIPS stats:` with `AppendStatsExtended` (21 lines in the form `\t    name: value`: mean, trim10, trim5, median, gmean, min, p1, p5, p25, p75, p95, p99, max, range, IQR, stddev, CV, skew, 1st half, 2nd half, N); then the same `JIT impact` line. There is no per-iteration MIPS list in verbose mode.
- `-d` (in `Normal`/`Verbose`, not in `-q`): `Disassembly:` followed by `DisassembleToString()` for the case.

The summary is appended in both parent modes regardless of `-q`/`-v`. It pairs cases by stripping the `_Asm` suffix (case-insensitive, sorted by base name) and prints two tables:
1. `SUMMARY (MIPS: trim10 = ...)`: `Benchmark`, `C steps(M)`, `Asm steps(M)`, `Steps C/Asm` (= C `StepsOnce` / Asm `StepsOnce`), `C MIPS`, `Asm MIPS` (= `TrimmedMean10`), `MIPS Asm/C` (= Asm / C), `C CV%`, `Asm CV%` (= CV of MIPS * 100), `C ns/i`, `Asm ns/i`.
2. `SUMMARY: TOTAL TIME`: `Benchmark`, `C steps(M)`, `Asm steps(M)`, `C total(s)`, `Asm total(s)`, `C mean(s)`, `Asm mean(s)`, `C min(s)`, `Asm min(s)`, `Asm/C(t)` (= C total / Asm total; `> 1` means Asm is faster).

Missing sides (prepare/child failure) are shown as `-`; a ratio is `-` unless both values are `> 0`.

Console progress (in-process): `PrintTestHeader` prints `=== [i/N] Name  (warmup=W, runs=R) elapsed <time> ===` when `!Console.IsOutputRedirected`. `PrintProgress` draws with `\r` a line with a marker (`+` done, `✗` fail, `-` otherwise), per-test/total percentages, a 24-character bar (`▓`/`░`) and ETA, truncated/padded to `Console.WindowWidth` (minimum 60, fallback 140); with redirected output it instead prints `[i/N] name phase done/total` every 10th phase step and on `done`/`fail`. In `--isolate` there is no progress bar: the parent prints `Изолированный запуск: ...`, `[run ] Name`, `[done] Name (Xs)`, `[fail] ...` (stderr) and at the end `Всего: Xs (успешно K/N)`.

Text log: `logs/result_Benchmark_Logs_{yyyy-MM-dd_HH-mm-ss}.txt` under `AppDomain.CurrentDomain.BaseDirectory` (the `logs` directory is created). It contains the per-test reports (in the selected output mode) and both summary tables; console progress/headers are not in the log.

With `--csv`, `Path.ChangeExtension(path, ".csv")` gives `logs/result_Benchmark_Logs_{timestamp}.csv` next to the text log: header `test,iter,elapsed_s,mips,steps`, then one row per measured iteration (warmup excluded); `iter` is 1-based, elapsed is `F6` invariant, MIPS is `F2` invariant, and `steps` is the case's `StepsOnce` - the same value for every row of the case (per-iteration steps are not exported to CSV). CSV is written only by the parent modes.

Child mode (`--child`) writes only the camelCase JSON described above to `--json`; it does not write `logs/` or CSV.

### Platform limitations

- `--isolate` starts the same executable via `Environment.ProcessPath`; if that path is missing or is the `dotnet` host, it uses `dotnet exec <entry.dll>` via `Assembly.GetEntryAssembly()?.Location`. With `PublishSingleFile` that location is empty, so `MakeChildPsi` throws `InvalidOperationException` ("Single-file publish не поддержан для --isolate..."). Use an apphost build or omit `--isolate` (in-process is the default without it). The error text suggests `--in-process`, but such a flag does not exist in `ParseArgs`.
- `SaveAndPrint` calls `Console.ReadLine()` only when `!Console.IsInputRedirected`, so redirected/headless input does not block waiting for Enter; there is no `Console.Clear()` anymore.
- The benchmark does not change process priority or CPU affinity.
- `--parallel N` with `--isolate` runs several benchmark children at once; they compete for CPU, so absolute MIPS are lower and not comparable with `--parallel 1`.
- `--isolate` only isolates cases from each other; JIT tiering still happens within a case, so warmup is still needed.
- Console output contains Cyrillic and box-drawing characters; `Console.OutputEncoding` is not set by the program (see [What to fix, item 7](#what-to-fix)).

### What this module does not do

- It is not a library - the CLI is an `Exe`; `Nantuc.Benchmarks.Core` is a library.
- It does not publish results to external storage (BenchmarkDotNet-style baseline) - only `logs/*.txt` (plus optional `.csv`); the child JSON is temporary.
- It does not compare Nantuc versions with each other - it only measures the current one.
- It does not provide a user-facing case or language filter: parent modes always run all 28 cases; `--child <Name>` is an internal single-case JSON path, not a filter for reports.
- It does not use `BenchmarkDotNet` - everything is manual so that `LaunchOptions(ShowTimer: true)` and the returned `ProcessorResult` can be controlled, with no dependency on `VmHost` inside a third-party framework.
- It does not test multithreading - each case is single-threaded; in-process uses one `Device` for everything, isolated mode uses one per child, and `--parallel` only runs independent child processes concurrently.

## What to fix

In descending order of severity. File/method references.

1. **`BenchRunner.PeakMips`/`StepsOnce` - uses `StepsLogs[0]`, not the minimum/median.**  
   File: `BenchRunner.cs`, properties `PeakMips` and `StepsOnce`.  
   `StepsOnce = _stepsLogs[0]` (or 0 when empty) - if the first run behaved differently (for example, GC between `TryPrepare` and the first `RunOnce`), the step count may differ from later runs. `PeakMips = StepsOnce / Min(Elapsed)` mixes steps from one run with time from another.  
   Fix: `StepsOnce` -> `_stepsLogs.Min()` (or `Median`), `PeakMips` -> `_stepsLogs.Zip(_elapsedSecondsLogs).Max(p => p.First / p.Second / 1e6)`.

2. **`BenchRunner.Warmup`/`RunOnce` - warmup writes to empty lists.**  
   File: `BenchRunner.cs`, methods `Warmup` and `RunOnce`.  
   `Warmup` calls `Launch([], [], [], ctx)` - `Metric` adds entries to lists that are immediately discarded. Allocation per warmup run (3 lists) is minor but ugly.  
   Fix: accept `null`/empty log lists and skip adding in that case, or provide a separate overload without lists.

3. **`BenchCase.ExpectedInstructions` is not used.**  
   File: `BenchCase.cs` (field) + `Program.cs` (all `new BenchCase(...)` calls omit it) + `BenchRunner` (does not read it).  
   The field exists, but `BenchRunner` does not compare actual `StepsLogs` against expected values. If the VM produces an anomalous step count (for example, due to a bug in `Processor.Step`), the benchmark will not notice - MIPS will be "correct", but steps will not.  
   Fix: in `BenchRunner.RunOnce` after a run: `if (_case.ExpectedInstructions is { } expected && steps[^1] != expected) Console.Error.WriteLine($"Steps mismatch: expected {expected}, got {steps[^1]}");`. Fill in `ExpectedInstructions` for all cases (values can be taken from a reference run).

4. **`Program.cs` - `PrintProgress` for `fail` passes `done=0, phaseTotal=0`.**  
   File: `Program.cs`, `RunParentInProcess`, branch `if (!runner.TryPrepare())`:
   ```csharp
   PrintProgress(testIndex, testTotal, name, "fail", 0, 0,
                 phaseTotal, phaseTotal, globalStep, totalSteps, forceNewLine: true, failed: true);
   ```
   `done=0, phaseTotal=0` - not used in `phaseStr` (`phase == "fail"` -> `$"{phase,-4}"`), but redirected output prints `[i/N] name fail 0/0`, and in the interactive branch `testPct = phaseStepsTotal <= 0 ? 1.0 : ...` gives `phaseStep/phaseTotal = 1.0`. Not a bug, but the "0, 0" parameters are misleading - either pass `phaseTotal, phaseTotal` or add a comment.

5. **`Stats`/`StatsResult` recompute on every access (`OrderBy().ToArray()` per call).**  
   File: `Stats.cs`, `StatsResult.cs`.  
   `StatsResult` stores the original list reference; every property access calls `Stats` again, and `Percentile`, `Median`, `TrimmedMean` sort with `OrderBy().ToArray()`. Report code reads `e.Min`, `m.CV`, etc. repeatedly, so a run with large `Runs` redoes sorting/aggregation many times.  
   Fix: snapshot the values and compute sorted data once in `From` (or cache a sorted array and derived values in the struct).

6. **`BenchRunner.cs` - `ListExtensions` in the same file.**  
   File: `BenchRunner.cs`, `file static class ListExtensions`.  
   `ComputeVariance` is the only extension in the project and sits next to `BenchRunner`. This is inconvenient for navigation.  
   Fix: move it to `Stats.cs` as `public static double Variance(IReadOnlyList<double> v)` and do not make it an extension (an extension on `IReadOnlyList<double>` is questionable practice and conflicts with `System.Linq`).

7. **`Program.cs` - Cyrillic console output without setting `Console.OutputEncoding`.**  
   File: `Program.cs` (messages like "Логи сохранены...", "Неизвестный аргумент...", "Изолированный запуск...", the progress bar).  
   In a Windows console with code page 866/1251, Cyrillic and box-drawing characters may appear garbled if `Console.OutputEncoding` is not set.  
   Fix: set `Console.OutputEncoding = System.Text.Encoding.UTF8;` at the beginning of `Main` (or `Console.OutputEncoding = new UTF8Encoding(false)` for CI).

8. **`BenchRunner.TryPrepare` - `Program = res` before `TryLoadProgram`.**  
    File: `BenchRunner.cs`, `TryPrepare`:
    ```csharp
    var ctx = _host.Emulator.GetDeviceContext(_deviceId)!;
    Program = res;
    if (!ctx.TryLoadProgram(res.Program, 0, out string? errorMath)) { ... return false; }
    ```
    If loading fails, `Program` is already set while `IsPrepared = false`. If the calling code looks at `Program`, it will see a "successful" compilation even though the program was not loaded.  
    Fix: set `Program = res` after successful loading. Or document that `Program` is the compilation result, not the load result.

9. **`BenchRunner.TryPrepare` - hardcoded `optimize: true`, while no rules are registered and IR is not called.**  
    File: `BenchRunner.cs`, `TryPrepare` + `BenchCase.cs`.  
    `optimize: true` is hardcoded and `BenchCase` has no optimization selection; the default `AstOptimizer`/`IROptimizer` rule lists are empty and `Compile` does not invoke the IR pipeline (see [Special notes](#special-notes)). Today the flag has no observable effect.  
    Fix: either register real optimization rules and expose `OptimizeAst`/pipeline choice in `BenchCase`, or remove the misleading flag until there is something to optimize.

10. **No case filter: a full run is 2240 VM launches.**  
    File: `Program.cs`, `AllCases` + `ParseArgs`.  
    `-r` and `-w` change the run count for all 28 cases at once; there is no public way to run only `Call`/`Call_Asm` or only the C half (`--child` is internal and emits JSON only). For iteration this forces waiting for all 28 cases.  
    Fix: add `-c <name[,name]>` (filter by case name, exact or wildcard) and/or `-l c|asm` (language filter), applying them before constructing `runners`.

11. **C and Asm cases measure different integer widths.**  
    File: `SourceCasesNantucC.cs` (all accumulators are `int`) + `SourceCasesNanasm.cs` (both in `Nantuc.Benchmarks.Core`).  
    C `int` is 32-bit, while the Asm programs keep values in 64-bit registers. Three pairs therefore compute different results (`Math`, `Mul`, `DivMod` - see the table in [Special notes](#special-notes)) and are not like-for-like.  
    Fix: either make the Asm cases mask/truncate to 32 bits (`CASTS`/`CASTZ` to `int`), or make the C cases use `long` - then the pair compares codegen, not width.

12. **In-process failure returns exit code 0.**  
    File: `Program.cs`, `RunParentInProcess`. On `!runner.TryPrepare()` it appends `Test '<name>': prepare failed`, advances progress and continues; the method always returns `0`. `--isolate` reports `FAILED: ...` and returns `1`.  
    Fix: track failed names and return `1` consistently, and include the failures in the summary/log.

13. **Missing/non-integer values for `-r`, `-w`, `--parallel` do not stop the run.**  
    File: `Program.cs`, `ParseArgs`/`TryReadInt`. `TryReadInt` prints an error and returns `false`; the `when` guard then fails and the switch reaches `default`, printing `Неизвестный аргумент` as well. Parsing continues with the previous/default values; only numeric `-r <= 0` / `-w < 0` exit with code `2`. `--parallel 0` or a negative value is silently clamped to `1`.  
    Fix: make a missing/non-integer value terminate with the same exit code and validate the parallel lower bound explicitly.

14. **`failed.Add` in `RunParentIsolated` is not synchronized.**  
    File: `Program.cs`, `RunParentIsolated` task lambda. With `--parallel N` (`N > 1`) several continuations can call `failed.Add` concurrently; `List<string>` is not thread-safe, so names can be lost or the list corrupted.  
    Fix: lock around `Add` or use `ConcurrentBag<string>`.

15. **Quiet mode (`-q`) suppresses `-d`.**  
    File: `Program.cs`, `AppendBenchReport`. The early return for `Quiet` happens before the JIT line and the disassembly block, so `-q -d` computes/passes `ChildResult.Disassembly` but never prints it.  
    Fix: print the disassembly before the quiet return, or reject/ignore `-d` explicitly.

16. **CSV `steps` column repeats `StepsOnce` for every row.**  
    File: `Program.cs`, `SaveAndPrint` + `runRows` construction. The CSV loop writes the single `StepsOnce` value for all measured iterations; per-run steps exist in `BenchRunner.StepsLogs`, but are not passed (and `ChildResult` carries only `StepsOnce`).  
    Fix: pass per-iteration steps (and add an array to `ChildResult` for isolated mode), or rename the column to `steps_once`.

17. **An error message mentions a non-existent `--in-process` flag.**  
    File: `Program.cs`, `MakeChildPsi` (`"Используйте apphost или --in-process (без --isolate)."`). `ParseArgs` has no `--in-process`; in-process is simply the default without `--isolate`.  
    Fix: change the message to "без --isolate" or add the flag.

---
