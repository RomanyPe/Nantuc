# OtherLangs Benchmarks
> `[← Root](../../README.md)`

Comparison of the [Nantuc](https://github.com/RomanyPe/Nantuc) virtual machine with other programming languages on an identical set of cases from [`SourceCasesNantucC.cs`](../Nantuc.Benchmarks.Core/SourceCasesNantucC.cs) (the shared `Nantuc.Benchmarks.Core` project).

## Why this exists

[`Nantuc.Benchmarks.BenchmarkDotNet`](../Nantuc.Benchmarks.BenchmarkDotNet/README.md) measures Nantuc performance **in-process** via BenchmarkDotNet. This is convenient for regressions, but it does not allow comparison with other languages: they require separate processes, their own runners, and their own warmups.

`OtherLangs` is a separate measurement channel: each solution (Python, Lua, LuaJIT, Ruby, JS, C, C++, C#, Java, Rust) runs in its own native environment, and the results are consolidated into a single file. The **interpreter** solutions (Python, Lua, LuaJIT, Ruby, JS) are driven by the `runner`; the **compiled** ones (C, C++, C#, Java, Rust) are built and launched by hand - see [Compiled languages](#compiled-languages-c-c-c-java-rust).

**BDN and OtherLangs are intentionally not mixed:**

- BDN is optimized for C# and in-process measurements (JIT warmup, GC control, statistics).
- Other languages require their own tools (CPython, PUC Lua, MRI, V8, JVM, .NET, LLVM).
- Trying to wrap foreign processes in a `[Benchmark]` method produces distortions: process startup noise, lack of warmup, timeouts.

Bottom line: **BDN is for Nantuc regressions, OtherLangs is for comparison with other languages.** They are consolidated at the report level, not at the runner level.

## Structure

```
OtherLangs/
├── README.md
├── README.ru.md
├── langs.json              # manifest: id, name, category, run, cwd (interpreters only)
├── runner/
│   └── run.py              # cross-platform Python runner (the only runner script)
├── python/benchmarks.py
├── lua/benchmarks.lua
├── luajit/benchmarks.lua
├── ruby/benchmarks.rb
├── javascript/benchmarks.js
├── c/benchmarks.c
├── cpp/benchmarks.cpp
├── csharp/
│   ├── BenchmarksProject.csproj
│   └── benchmarks.cs
├── java/Benchmarks.java
└── rust/
    ├── Cargo.toml
    └── benchmarks.rs
```

`langs.json` lists five interpreter entries: `python`, `lua`, `luajit`, `ruby`, `javascript`. Their categories are `scripting` (`python`, `lua`, `ruby`) and `jit` (`luajit`, `javascript`); the category is metadata only. The compiled languages are not in the manifest.

## Output contract

Each program must print results **to stderr** (the runner reads both stdout and stderr - in case the language writes to the wrong place) in the format:

```
<Name>  <seconds> s  (result=<N>)
```

Example:

```
Call          1.2345 s  (result=1250025000)
Math          0.5678 s  (result=3200040000)
```

The timings above are illustrative; the results are the current values for the arbitrary-precision group such as Python (32-bit `int` languages return `-1094927296` for `Math`).

Requirements:

- `<Name>` - the case name from `SourceCasesNantucC` (`Call`, `Math`, `AluTput1`, `AluTput4`, `AluTputMixed`, `Memory`, `BitOps`, `Mul`, `Branch`, `DivMod`, `Recursion`, `Pointer`, `Struct`, `Sort`).
- `<seconds>` - a real number, with a **dot** as the separator (not a comma).
- `<N>` - an integer recorded in the `result` field. The runner does **not** validate it against expected values; it is useful for manual cross-language correctness checks and prevents JIT compilers from eliminating the loop entirely.

This exact format is already implemented in the scripts for all languages. If you add a new language, preserve the format; otherwise the `runner` will not parse it. Note that `<N>` must be a plain integer: a result like `Infinity` (which JavaScript produces for `Mul`, see below) does not match the parser and the case silently disappears from `results.json`.

## Scripting languages (Python, Lua, LuaJIT, Ruby, JavaScript)

These languages are run **directly by the interpreter**, without a separate build. The `runner` checks that the executable named in `run[0]` exists in `PATH`, runs the script from the corresponding `cwd` directory, and parses the results.

### Prerequisites

| Language | Interpreter in `PATH` | Check |
|---|---|---|
| Python | `python` | `python --version` |
| Lua (PUC) 5.3+ (bitwise operators are used) | `lua` | `lua -v` |
| LuaJIT | `luajit` | `luajit -v` |
| Ruby (MRI) | `ruby` | `ruby --version` |
| JavaScript | `node` | `node --version` |

The runner does not guess names or try aliases: only `shutil.which(run[0])` is checked, and if it is missing the language is skipped with a warning. If the executable has another name (`python3.12`, `lua54`), adjust the `run` array in `langs.json`; it defines the exact launch command.

### Running

**Python (cross-platform):**

```bash
cd OtherLangs/runner
python run.py
```

The script reads `../langs.json`, runs every available language, and writes `bin/results.json` and `bin/results.csv` by default, relative to the `runner/` directory (not relative to the caller's working directory). The older PowerShell runner (`run.ps1`) no longer exists.

### Useful flags

| Purpose | Flag | Default |
|---|---|---|
| Only selected languages | `--langs python ruby` | all manifest entries |
| Only selected cases in the collected output | `--cases Math Sort` | all parsed cases |
| Timeout per process launch, sec | `--timeout 600` | `300` |
| Repeats per case (minimum across launches is kept) | `--repeat 5` | `1` |
| Verbose (exit code and wall time; raw stderr when nothing was parsed) | `-v` / `--verbose` | off |
| Output JSON file (relative paths resolve against `runner/`) | `-o foo.json` / `--output foo.json` | `bin/results.json` |

`--cases` filters **after** the benchmark script has run: every script still executes all its cases on each repeat, and only the matching ones are written to the output and pivot table. `--timeout` applies to each subprocess launch. `--langs` filters the manifest entries, so unselected languages are not started.

Example: only Python and Lua, only `Call` and `Math` in the output, three repeats:

```bash
python run.py --langs python lua --cases Call Math --repeat 3
```

### Output

- `runner/bin/results.json` - an array of records `{lang, language, category, case, seconds, result}`.
- `runner/bin/results.csv` - the same in CSV.
- `-o <file>` changes the JSON path; the CSV is written next to it with the same stem and the `.csv` suffix.
- A summary table is printed to the console: rows are cases in alphabetical order, columns are language ids, values are seconds (the minimum across repeats when `--repeat` was used).

### Python and Ruby: integers, division, and `Mul`

Python and Ruby are the two scripting languages here whose integers are **arbitrary precision**: CPython `int` and MRI `Integer` grow as needed, while Nantuc C, C, C++, C#, Java, and Rust wrap at a fixed width. That difference has to be emulated in the scripts, and it directly affects the `Mul` case.

**`Mul`.** The original `mulMc` multiplies `r0` by 3 80,000 times. In C-like languages `r0` is a 32-bit `int`, so the value wraps on every iteration. Without extra work, Python and Ruby would instead build a number with ~38 thousand decimal digits: the loop would turn into a BigInt benchmark and the interpreter would slow down as the number grows. Therefore both scripts mask the product after every multiplication and reinterpret the final value as signed:

```python
r0, r1, r6 = 1, 3, 80_000
mask = 0xFFFFFFFFFFFFFFFF
while r6 != 0:
    r0 = (r0 * r1) & mask
    r6 -= 1
return r0 if r0 < 0x8000000000000000 else r0 - 0x10000000000000000
```

Ruby does the same with `0xFFFFFFFFFFFFFFFF` and the same signed reinterpretation. Consequences:

- The measured time includes **big-integer multiplication plus masking on every iteration**. In CPython any value above 2^30 is already a multi-digit integer, and in MRI above 2^62 it is a `Bignum`, so `Mul` measures a bignum multiply+mask, not a native 64-bit multiply. Do not compare Python/Ruby `Mul` with C/C++/Rust; compare it within the BigInt group.
- The emulation wraps at **64 bits**, while Nantuc C `int` is **32 bits**. The scripted result is `7096352834281527809`; Nantuc's C `Mul` returns `3136001` (32-bit wrap). The 64-bit value matches the **`Mul_Asm`** case in `Nantuc.Benchmarks` (64-bit registers), not `Mul`.
- C, C++, C#, Java, and Rust use `int` (32-bit) for this case, so their `result` is the same 32-bit value as Nantuc's `Mul`; PUC Lua 5.3+ has 64-bit integers and lands on the 64-bit value. LuaJIT runs the same Lua script but uses double numbers, so it is not part of the 64-bit-integer group and its `Mul` should be treated separately. JavaScript is different again: it uses doubles, `3^80,000` overflows to `Infinity`, the line `<Name> ... (result=Infinity)` does not match the runner's regex, and `Mul` is simply missing from the JS results.

**`DivMod`.** Python `//` and Ruby `/` with two integers are **floor division**; Nantuc C `/` truncates toward zero. The case uses positive operands only, so both agree: the current 30,000-iteration loop produces `4350075000` in Python/Ruby and in the 64-bit-accumulator ports, and `%` follows the same rule. Nantuc C's own `DivMod` accumulates in a 32-bit `int` and wraps to `55107704`; `DivMod_Asm` keeps the 64-bit value `4350075000`. With negative operands the floor/truncation results would diverge.

**`BitOps`.** Python and Ruby bit operations on negative values behave as infinite two's complement, so no masking is needed; the case still degenerates to zero after the first iteration, as everywhere else.

**`Memory`, `Pointer`, `Struct`.** These cases are emulated with lists/arrays/tuples and are implemented slightly differently from each other: Python's `bench_memory` sums with an explicit loop, Ruby's uses the C-level `Array#sum`; Ruby's `bench_call` goes through `Proc#call`, Python's through a nested `def`. The rows compare implementations, not "language speed".

## Compiled languages (C, C++, C#, Java, Rust)

All compiled solutions use the same 14 cases and the same output format as the scripting ones. They are **not** listed in `langs.json` and are **not** launched by the runner: build and run them by hand. **Build time is not included in the measured time** - the program times only its own loops, so build in advance.

Each benchmark performs one warmup run before measurement (`main` calls each case once, then again with the timer). For JIT languages this is not enough; details below.

### Quick cheat sheet

| Language | Build | Run |
|---|---|---|
| C | `gcc -O2 -fwrapv benchmarks.c -o benchmarks` | `./benchmarks` |
| C++ | `g++ -O2 -fwrapv benchmarks.cpp -o benchmarks` | `./benchmarks` |
| C# | `dotnet run -c Release` | (launches immediately) |
| Java | `javac Benchmarks.java` | `java Benchmarks` |
| Rust (Cargo, after fixing the path mismatch - see [Rust](#rust)) | `cargo build --release` | `./target/release/benchmarks` |
| Rust (rustc) | `rustc -O benchmarks.rs -o benchmarks` | `./benchmarks` |

### C

```bash
cd OtherLangs/c
gcc -O2 -fwrapv benchmarks.c -o benchmarks
./benchmarks
```

- `-fwrapv` **is mandatory**: in C, signed `int` overflow is UB, and without the flag the compiler is free to eliminate loops or fold them into a constant (the arithmetic in the cases intentionally overflows in the same way as in Nantuc and the original `SourceCasesNantucC`).
- `-O2` is the standard level; `-O3` and `-march=native` will give different numbers, but that is already a different baseline - record it in the report.
- `sum_fn` is marked `__attribute__((noinline))` - real call overhead is measured, as in C++ and Rust.

### C++

```bash
cd OtherLangs/cpp
g++ -O2 -fwrapv benchmarks.cpp -o benchmarks
./benchmarks
```

Same as in C: `-fwrapv` is mandatory, `-O2` is the default, `sum_fn` is marked `[[gnu::noinline]]`.

### C#

```bash
cd OtherLangs/csharp
dotnet run -c Release
```

If you want to separate build from run:

```bash
dotnet build -c Release -o ./out
dotnet ./out/BenchmarksProject.dll
```

- The target framework is `net10.0` (see `BenchmarksProject.csproj`). It **unconditionally** has `<Optimize>true</Optimize>`, so `-c Release` mainly affects output paths, not codegen. Nevertheless, `-c Release` is a convention that most readers expect, and it is worth following.
- `Sum` is marked `[MethodImpl(MethodImplOptions.NoInlining)]` - intentionally, to measure call overhead. The other benchmark methods are invoked via `Func<long>[]`, which also inhibits inlining.
- !!️ **Warmup: one call is not enough.** RyuJIT compiles a method on first call, and tiers (tiering) take seconds to warm up. For fair numbers, use **BenchmarkDotNet** (`[Benchmark]`, `[WarmupCount]`, `[IterationCount]`, `[MemoryDiagnoser]`): it warms up itself, isolates the JIT phase, and provides statistics. The numbers from the current one-off measurement are a guide, not the truth.

### Java

```bash
cd OtherLangs/java
javac Benchmarks.java
java Benchmarks
```

- `javac` does not need flags: `int` overflow in Java is defined as wrapping, so no `-fwrapv` equivalent is required.
- !!️ **Warmup: one call is not enough.** HotSpot C2 compiles a method after ~10,000 calls/iterations. For fair numbers, use **JMH** (`org.openjdk.jmh`): `@Benchmark`, `@Warmup`, `@Fork`, `@BenchmarkMode(Mode.AverageTime)`, `@State`.
- If you want to force C2 in the current one-off measurement, add `-Xbatch`: compilation happens synchronously on the first "hot" call. Note that this **changes the picture**: without a profile, deoptimizations behave differently than in "normal" mode. For comparisons, JMH is better than `-Xbatch`.

### Rust

**Via Cargo (`Cargo.toml` exists, but currently has a path mismatch):**

```bash
cd OtherLangs/rust
cargo build --release
./target/release/benchmarks
```

`Cargo.toml` declares one binary - `[[bin]] name = "benchmarks"`, `path = "main.rs"`, but the source file in the repository is `benchmarks.rs`. As checked in, Cargo will look for the missing `main.rs`; align `path` with `benchmarks.rs` (or add `main.rs`) before using this route. The release profile itself is configured with `opt-level = 3`, `lto = "fat"`, `codegen-units = 1`, `panic = "abort"`, `overflow-checks = false`, `debug = false`, `strip = "symbols"`.

**Directly with `rustc` (works with the checked-in `benchmarks.rs`):**

```bash
rustc -O benchmarks.rs -o benchmarks
./benchmarks
```

- `-O` enables `opt-level=2` and **disables** `debug-assertions`, and therefore overflow checks - which is what we want: the code intentionally uses `wrapping_add` / `wrapping_sub` / `wrapping_mul` to match C/C++ with `-fwrapv` and Nantuc.
- `sum_fn` is marked `#[inline(never)]` - real call overhead is measured.
- `bench_pointer` uses `*mut i32` and `add` - real pointer arithmetic (unlike the emulation in scripting languages).

### What to keep in mind when comparing numbers

1. **`Call` in compiled and scripting languages means different things.** In C/C++/Rust the function is genuinely not inlined (`noinline` / `#[inline(never)]`), and the call goes through `call`. In C#/Java inlining is decided by the JIT (we force `NoInlining` only on `Sum`). In Python/Lua/Ruby the call is interpreted. Do not compare `Call` between groups head-on.

2. **`Pointer` in C/C++/Rust is real pointer arithmetic.** In Python/Ruby/JS/Lua it is emulation via array/table indices. Compare this case **within a group** (whose emulation is more efficient), not between groups.

3. **`Struct` in the three groups is three different memory models:**
   - C/C++/Rust - a flat array of structs/`Vec<Point>`, fields packed;
   - C# - an array of `readonly struct Point` (value type, no boxing);
   - Java - an array of `Point` objects (each a separate object on the heap, references);
   - scripting - an array of dictionaries/objects.

   The numbers reflect these models specifically, not "language speed in general."

4. **`BitOps` degenerates after the first iteration** (`r0 = 1 >> 1 = 0`) because the case is copied one-to-one from `SourceCasesNantucC`. This is expected and the same for all languages.

5. **`Mul` is the one case where the numeric model differs.** C/C++/C#/Java/Rust compute a 32-bit wrapping `int`; PUC Lua 5.3+, Python, and Ruby compute a 64-bit wrapping value (Python/Ruby through an explicit mask, see [Python and Ruby](#python-and-ruby-integers-division-and-mul)); LuaJIT uses double numbers and is not in the 64-bit-integer group; JavaScript overflows to `Infinity` and its `Mul` row is absent. Compare `Mul` only within a group, and remember that in `Nantuc.Benchmarks` the 64-bit result corresponds to `Mul_Asm`, not `Mul`.

6. **A single run is not the truth.**
   - C/C++/Rust: restart the binary 5–10 times, take the median (noise from ASLR, CPU governor, turbo boost).
   - C#/Java: **only** BenchmarkDotNet / JMH. Without them, variance easily reaches 2–3× due to JIT tiers and deoptimizations.
   - `--repeat` in the runner averages noise between process launches, but not within a process - this is not enough for JIT.

7. **Build time is not included in the measurement.** `gcc`/`g++`/`javac`/`dotnet build`/`cargo build` are a separate step; the runner does not launch them. If you run the benchmark "with one command" (`cargo run --release`, `dotnet run`), the build will also not be included in the measurement, but the runtime behavior itself may differ (for example, `dotnet run` may start slightly differently than `dotnet ./out/BenchmarksProject.dll`).

## Measurement conditions

Numbers only mean something together with the conditions they were taken in. Two modes are used; **never put their results in one table**.

### Fresh (cold) environment - for numbers you can publish

A clean measurement: a fresh OS boot, no interactive user, a cold CPU.

- Reboot the OS and let the machine sit idle for 5-10 minutes: page caches settle, post-boot background work (indexing, updates, telemetry) finishes, and the CPU is at its idle temperature.
- Do not start a browser, IDE, messengers, or anything else that keeps cores busy.
- AC power, "High performance" power plan (`powercfg /setactive SCHEME_MIN` on Windows); turbo boost and thermal throttling are not "preheated".
- Fixed versions: the same interpreter/runtime versions (`python --version`, `lua -v`, `node --version`, `ruby --version`, `java -version`, `rustc -V`), the same binary, the same build flags.
- Do not change core affinity or priority for the run.
- Run it once, right after boot: the first process launch pays for cold file caches and a cold JIT.

This gives the highest and most reproducible numbers. It is a "lab" figure: a real session will be slower.

### Real work - for the numbers a user actually sees

The benchmark is simply run without tying it to OS state: in the middle of a working day, with the browser and IDE open, on battery, after hours of uptime.

- Run it whenever convenient - no reboot, nothing closed.
- Do not change the power plan, affinity, or priority for the run.
- Record the context: uptime, CPU load, power source, what else is running.
- Compare only within the same machine, session, and interpreter versions.

These numbers are not reproducible and are lower than in a cold environment; they answer "how fast is it for me right now", not "how fast is language X".

### Rules for both modes

- Never compare cold-environment numbers with real-work numbers, or numbers from different machines: frequency, affinity, JIT, GC, and thermal throttling dominate.
- Warmup/JIT tiers are not a substitute for a fresh environment: they remove compilation effects, but not background load or a hot CPU.
- Record the conditions (CPU model, OS, interpreter/runtime versions, build flags, power plan, uptime, what was running) next to the results - without them `results.json` cannot be compared with anything.

## How to add a new language

1. Create a subdirectory `OtherLangs/<lang-id>/` with the source file `benchmarks.<ext>`.
2. Implement all 14 cases while preserving the output format.
3. Add an entry to `langs.json`:

   ```json
   {
     "id": "mylang",
     "name": "MyLang 1.0",
     "category": "scripting",
     "run": ["mylang", "benchmarks.mylang"],
     "cwd": "mylang"
   }
   ```

   The `category` field is one of `scripting` / `jit` / `native`. It is used only for grouping in reports; it does not affect execution.

4. Run the `runner`. If the executable named in `run[0]` is found by `shutil.which`, the language will appear in `runner/bin/results.json`.

No changes to `runner/` are needed for an interpreter. A compiled language can also be listed in the same manifest, but the runner does not build it: `run[0]` must already exist and be discoverable by `shutil.which` (a bare name in `PATH` or an absolute path), because the existence check happens before `cwd` is applied. A relative `./benchmarks` may not resolve from the runner directory.

## What to keep in mind when reading the results

1. **A single run is a guide, not the truth.** For stable numbers:
   - C/C++/Rust - restart the binary 5–10 times, take the median;
   - C#/Java - use BenchmarkDotNet / JMH (see the compiled languages section);
   - Python/Lua/Ruby - the `--repeat` flag reduces noise, but a 5–15% spread remains due to the OS; for serious conclusions, run on an isolated machine and follow [Measurement conditions](#measurement-conditions).

2. **`Call` is not semantically uniform.** In C/C++/Rust the function is marked `noinline` - real call overhead is measured. In C#/Java inlining is left to the JIT - what the JIT decides is measured. In Python/Lua/Ruby the call is interpreted. Directly comparing these numbers between groups is comparing different things.

3. **`Pointer` and `Struct` in scripting languages are emulation.** In Python it is work with a list, in Ruby with an array, in JS with `Int32Array`. In C/C++/Rust it is real pointer arithmetic. Compare these cases **within a group** (whose emulation is more efficient), not between groups.

4. **`BitOps` in the original degenerates** after the first iteration (`r0 = 1 >> 1 = 0`) because it is copied one-to-one from `SourceCasesNantucC`. This is expected and the same for all languages.

5. **`Sort` (bubble sort)** is the case most sensitive to cache locality and branch prediction. Its relative share of the run depends on the language/runtime; check the collected timings rather than assuming it dominates.

6. **`Mul` mixes several numeric models.** 32-bit wrapping `int` in C/C++/C#/Java/Rust (and in Nantuc's C `Mul`), 64-bit wrapping in PUC Lua 5.3+/Python/Ruby (and in Nantuc's `Mul_Asm`), double arithmetic in LuaJIT (not the 64-bit integer model), and double overflow to `Infinity` in JavaScript, whose `Mul` row is therefore missing from `results.json`. See [Python and Ruby](#python-and-ruby-integers-division-and-mul) for the details.

7. **Different interpreter versions produce different numbers.** Specify versions (`python --version`, `lua -v`, `node --version`, `ruby --version`) in reports - otherwise comparisons between runs are meaningless.

## License and contributions

The scripts are Apache 2.0, like all of Nantuc. PRs with new languages and cases are welcome: the main thing is to preserve the output format and add an entry to `langs.json`.
