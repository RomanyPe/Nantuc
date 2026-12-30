# Nantuc - README

[Русская версия](README.ru.md)

> A toolkit for executing bytecode with its own C dialect, Nantuc C, Nanasm assembler, compiler, virtual machine, and public API for embedding.
> **Project version:** specified in `CHANGELOG.md`, semver guaranteed.
> Written in C# (.NET 10). Compiler and runtime are separated into layers, `unsafe` code is isolated in the core, and the public API is a thin facade with safe `Try*` methods and `IdState` diagnostics.

> **Live Demo (WebAssembly AOT):** Try the Nantuc C compiler, virtual machine, and playable Snake game directly in your browser without installation: **[romanype.github.io/Nantuc](https://romanype.github.io/Nantuc/)**

> [!IMPORTANT]
> Due to WebAssembly limitations, the multithreading flag must be enabled in the project file (`.csproj`) when using the synchronous `Device` (`AsyncDevice` does not have this issue); otherwise, a `PlatformNotSupportedException` will be thrown at runtime when working with threads and locks:
> ```xml
> <PropertyGroup>
>   <WasmEnableThreads>true</WasmEnableThreads>
> </PropertyGroup>
> ```

Here is the combined description:

**Nantuc** is a low-level scripting toolkit for .NET, intended for cases where you need C-level control but cannot trust the code. It includes the C-like Nantuc C language and the Nanasm assembler with a disassembler and step-by-step debugging, as well as a full pipeline: lexer, parser, AST optimizer, bytecode generator, assembler, and register VM with memory and a port bus. It includes I/O devices, explicit In/Out, an embedding API, a thin CLI (`nantuc`), and isolation so that a script crash does not crash the host.

The repository contains: Hello world in Nantuc C, a playable snake game (console and browser), an allocator test, a WAsm demo (Blazor WebAssembly), and two VM benchmarks.

## Contents
- [Quick start](#quick-start)
- [Key features](#key-features)
- [Safe API](#safe-api)
- [Architecture](#architecture)
- [Modules and NuGet](#modules-and-nuget)
- [Requirements](#requirements)
- [Build and run](#build-and-run)
- [Examples](#examples)
- [Metrics and quality](#metrics-and-quality)
- [Contributing](#contributing)
- [License](#license)
- [Links](#links)

## Quick start

Minimal example - compiling and running `Hello world` in Nantuc C with output via UART:

```csharp
using Nantuc.Common;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Extensions.StdLibraries;

const string source =
    """
    #include "print.nc"
    void main() { print("Hello world"); }
    """;

using var host = VmHostFactory.CreateDefault();

host.Project.SaveFileInclude("io.nanasm", Libraries.io_nanasm);
host.Project.SaveFileInclude("print.nc", Libraries.print_nc);

var result = host.RunAndKeep(source, SourceLanguage.NantucC, output: Console.Out);

if (!result.Success)
    Console.Error.WriteLine(string.Join("\n", result.Diagnostics));
```

Detailed example:

```csharp
using Nantuc.Common;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Emulator;
using Nantuc.VmApplication.Extensions.Emulator.IO;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Extensions.StdLibraries;

const string source =
    """
    #include "print.nc"
    void main() { print("Hello world"); }
    """;

using var host = VmHostFactory.CreateDefault();
host.Project.SaveFileProject("main.nc", source);
host.Project.SaveFileInclude("io.nanasm", Libraries.io_nanasm);
host.Project.SaveFileInclude("print.nc", Libraries.print_nc);

var vmState = host.Emulator.TryRegisterDevice(
    DeviceSpec.Create(RamSize.MB128, name: "ConsoleVM"),
    sector: 0, out int vmId);
if (vmState != IdState.Valid) { Console.Error.WriteLine($"register vm: {vmState}"); return; }

var uartState = host.Emulator.TryRegisterDevice(
    new QueuedIOStream(Console.Out, PortCharEncoding.Utf16),
    name: "console", sector: 1, out _);
if (uartState != IdState.Valid) { Console.Error.WriteLine($"register uart: {uartState}"); return; }

if (!host.Emulator.TryGetDeviceContext(vmId, out var vm)) { Console.Error.WriteLine("no ctx"); return; }

var compilation = host.Project.CompileToIR(baseAddress: 0, optimize: true).Build();
if (!compilation.Success)
{
    foreach (var e in compilation.Errors!) Console.Error.WriteLine(e);
    return;
}

if (!vm.TryLoadProgram(compilation.Program!, loadAddress: 0, out var error))
{
    Console.Error.WriteLine(error);
    return;
}

ProcessorResult result = vm.Run(new LaunchOptions(ShowTimer: true));
var fault = result.Fault;
if (fault.Status != BiosStatus.EndProgram)
    Console.Error.WriteLine($"VM fault: {fault.Status} at IP=0x{fault.InstructionPointer:X}");
```

Detailed walkthrough (explanation of ports `0x10`/`0x12`, `QueuedIOStream`, diagnostics) - in [`samples/Nantuc.Samples.Minimal/README.md`](samples/Nantuc.Samples.Minimal/README.md).

**The same via CLI (`nantuc`)** - the package is installed as a .NET global tool and covers the whole pipeline: `compile` -> `run` -> `disasm` (listing or Nanasm decompiler) + include management via `lib`.

```bash
# Install CLI as a .NET global tool
dotnet tool install --global Nantuc.CLI

# Compile project from current directory into ./bin (with optimizations)
nantuc compile -s ./bin -o

# Run with step limit and timer
nantuc run -p ./bin/program.bin -ram 8MB -l 500000 -t

# Disassemble first 128 bytes into ./out/result-decompile.txt
nantuc disasm -f ./bin/program.bin -cs 128 -s ./out

# Decompile code and .data back into compilable Nanasm (./out/result-decompile.nanasm)
nantuc disasm -f ./bin/program.bin -cs 128 -tn -s ./out

# Add include from file and check its presence
nantuc lib add -p ./print.nc
nantuc lib exist print.nc
```

Help for all commands - `nantuc help`. Details - in [`src/Nantuc.CLI/README.md`](src/Nantuc.CLI/README.md).

## Key features

- **Two languages**: Nantuc C (C-like: structures, pointers, arrays, `const`, `sizeof`, inline `asm`, `extern`, `#include`) and Nanasm (assembler with labels and size suffixes). Specifications - in [`src/Nantuc.Compiler/README.md`](src/Nantuc.Compiler/README.md).
- **Compiler from scratch**: lexer, recursive descent parser, AST, greedy register allocation, 32-bit bytecode code generation, `const`-correctness.
- **VM with isolated `unsafe`**: native RAM via `NativeMemory`, registers in `InlineArray` (no allocations per step), port bus with `address -> (device, offset)` routing.
- **Safe API**: `TryRegisterDevice`/`TryGetDeviceContext` instead of `id < 0` + `!`, `IdState` instead of magic `-1..-4`, `ProcessorResult` from `Run`/`DebugRun`, `TryLoadProgram` instead of exceptions, `Pause()`/`Resume()` for control from another thread.
- **Devices as first-class**: the VM itself is a device (`IPortController`) - VMs can be nested, UART, monitors, and keyboards can be connected.
- **Public API without hacks**: `VmHost` / `DeviceContext` / `VmHostProject` - all unsafe and native buffers are hidden in `Nantuc.Kernel`.
- **Disassembler and debugger**: code/data sections, text and structural output; `Debugger` on top of `DeviceContext` with `Step`/`StepOver`/`StepOut`/`Continue`/`RunToEnd`, breakpoints, `RequestStop` from another thread, best-effort call stack, RAM reading.
- **CLI `nantuc`**: thin wrapper over the public API (`compile`, `run`, `disasm`, `lib`, `help`), without its own compilation/execution logic; installed as a .NET global tool (`Nantuc.CLI`).
- **WAsm sample (`Nantuc.Samples.InWeb`)**: Blazor WebAssembly app with two pages - a universal Nantuc C program runner (`/`) and an interactive snake game on `<canvas>` (`/snake`). Demonstrates `RunStepMode`+`BatchStep` with cooperative yield via `SnakeCommander`, `MonochromeMonitor` 32×16, JS Interop, and `SynchronousIOStream` via `StringWriter`.
- **Optimizations**: infrastructure for custom (AST and IR) rules.
- **Two benchmarks**: manual `Nantuc.Benchmarks` (MIPS, stability, percentiles, CV, JIT-impact) and `Nantuc.Benchmarks.BenchmarkDotNet` on **14 Nantuc C cases**. Next to them - `OtherLangs`: the same 14 cases in Python, Lua, LuaJIT, Ruby, JS, C, C++, C#, Java, and Rust (separate runner, [`benchmarks/OtherLangs/README.md`](benchmarks/OtherLangs/README.md)).

## Safe API

The public `Nantuc.VmApplication` API follows the "Try + IdState + ProcessorResult" pattern:

| Scenario | Old (raw) path | Safe path |
|---|---|---|
| Device registration | `int id = RegisterDevice(...)` + check `id < 0` | `TryRegisterDevice(..., out int id)` -> `IdState` |
| Getting `DeviceContext` | `GetDeviceContext(id)!` | `TryGetDeviceContext(id, out ctx)` |
| Loading a program | `LoadProgram(...)` (throws) | `TryLoadProgram(..., out error)` |
| Starting the VM | `Run()` -> `void` | `Run(opt)` -> `ProcessorResult` (`Fault`, `Elapsed`, `Steps`) |
| Stopping by limit | `RunWithLimit(...)` | `Run(new LaunchOptions(StepLimit: N))` |
| Pause/resume | - (only `Stop` existed) | `Pause()` / `Resume()` - queue-based, safe from another thread |
| Step-by-step execution | - | `Debugger` (in `VmApplication.Extensions`) on top of `RunStepMode`/`StepDebug` |

- **`IdState`** (`Nantuc.Common`) - `Valid` (0, default) / `NotAssigned` (-1) / `SectorBusy` (-2) / `NoFreeSlot` (-3) / `Rejected` (-4) / `Unknown` (-5). **`default(IdState) == Valid`** - an uninitialized value is treated as success, so initialize explicitly if "not assigned" must be distinguishable.
- **`ProcessorFault`** (`Nantuc.Common`) - `(BiosStatus Status, ulong FaultData, ulong InstructionPointer, OpCode OpCode)`. On success `Status == EndProgram`; on failure - `DivOnZero`/`SegmentationFault`/... with exact `IP` and `OpCode`.
- **`ProcessorResult`** (`Nantuc.Common`) - `(ProcessorFault Fault, TimeSpan Elapsed, long Steps)`; returned by `Run`/`DebugRun`. Check the outcome via `result.Fault.Status`, and read duration and step count from `Elapsed`/`Steps`.
- **`IProcessorPolicy`** - used **inside** the VM; `Run`/`DebugRun` already return `ProcessorResult` with the final `Fault`, so a separate policy is not needed.
- **`Debugger`** (`Nantuc.VmApplication.Extensions.Debugging`) - does not add contracts to `Kernel`/`VmApplication`, works through the public API. Details - in [`Nantuc.VmApplication.Extensions/README.md`](src/Nantuc.VmApplication.Extension/README.md#отладчик).

## Architecture

The layers go bottom-up. Each subsequent layer depends only on the previous ones; there are no reverse dependencies.

```
┌──────────────────────────────────────────────────────────────────────────────────┐
│  Nantuc.Samples.*   Nantuc.Benchmarks.*   Nantuc.CLI                             │
│  (samples, end products, benchmarks, console interface)                          │
└──────────────────────────────────────────────────────────────────────────────────┘
                              │
┌──────────────────────────────────────────────────────────────────────────────────┐
│  Nantuc.VmApplication.Extensions                                                 │
│  (disassembler, debugger, I/O, standard optimizations, libraries, utilities)      │
└──────────────────────────────────────────────────────────────────────────────────┘
                              │
┌──────────────────────────────────────────────────────────────────────────────────┐
│  Nantuc.VmApplication                                                            │
│  (VmHost, DeviceContext, VmEmulator, VmHostProject, CompilationResult)           │
└──────────────────────────────────────────────────────────────────────────────────┘
              │                                │
┌──────────────────────────┐    ┌──────────────────────────────────────────────────┐
│  Nantuc.Compiler         │    │  Nantuc.Kernel                                   │
│  (Nantuc C + Nanasm)     │    │  (Processor, MemoryBus, PortBus,                 │
│  DirectAssembler         │    │   Device, ManagerDevices)                        │
│  / IRAssembler           │    │   Device, ManagerDevices)                        │
└──────────────────────────┘    └──────────────────────────────────────────────────┘
              │                                │
┌──────────────────────────────────────────────────────────────────────────────────┐
│  Nantuc.Contracts                                                                │
│  (IPortBus, IPortUse, IPortController, ProcessorSnapshot, ...)                   │
└──────────────────────────────────────────────────────────────────────────────────┘
              │                                │
┌──────────────────────────────────────────────────────────────────────────────────┐
│  Nantuc.Common            Nantuc.Diagnostics                                     │
│  (ISA, sizes, BiosStatus,      (ErrorCode, DiagnosticData,                       │
│   ProcessorFault, IdState)        ErrorReporter)                                 │
└──────────────────────────────────────────────────────────────────────────────────┘
```

Key invariants:
- **`Diagnostics` does not depend on any Nantuc project** - a compiler author does not pull in the unsafe core just for error codes.
- **The compiler does not depend on the runtime** - `Nantuc.Compiler` knows only `Common` + `Contracts` + `Diagnostics`.
- **`VmApplication` is the only module that knows both the compiler and the runtime**; it glues together "compile" and "run". The debugger, disassembler, and benchmarks live higher in the layers.
- **`Nantuc.CLI` is the top layer**: it contains no logic of its own, only parses arguments and calls `VmApplication`/`Extensions`.
- **`Nantuc.Samples.InWeb` is the top layer** (Blazor WebAssembly): it contains no VM logic of its own, only `VmHost` + `AsyncDeviceContext` + custom `IPortController` (`MonochromeMonitor`, `SnakeCommander`) and JS Interop for `<canvas>`.

## Modules and NuGet

All modules are published as NuGet packages on [nuget.org](https://www.nuget.org/profiles/RomanyPe) (author - `RomanyPe`). Install only what your scenario needs; transitive dependencies are pulled in automatically. Each module has its own README with details and examples.

| Package | Purpose | README |
|---|---|---|
| `Nantuc.Common` | Opcodes, registers, RAM/port sizes, `BiosStatus`, `ProcessorFault`, `ProcessorResult`, `IdState` (default = `Valid`), decoder | [README](src/Nantuc.Common/README.md) |
| `Nantuc.Contracts` | `IPortBus`, `IPortUse`, `IPortController`, `ProcessorSnapshot`, `IProcessorPolicy`, `OptimizationId` | [README](src/Nantuc.Contracts/README.md) |
| `Nantuc.Diagnostics` | `ErrorCode`, `DiagnosticData` (AOT-safe), `IErrorMessageProvider`, `ErrorReporter`, `CodeException` | [README](src/Nantuc.Diagnostics/README.md) |
| `Nantuc.Kernel` | `Processor`, `MemoryBus`, `PortBus`, `ManagerDevices` (`TryAddDevice` -> `IdState`), `Device` (`Run`/`DebugRun` -> `ProcessorResult`) | [README](src/Nantuc.Kernel/README.md) |
| `Nantuc.Compiler` | `Lexer`, `Parser`, AST, `FunctionGenerator`, `DirectAssembler`, `IRAssembler`, `AssemblerParser`, `IROptimizer`, `AstOptimizer`, `const`-correctness | [README](src/Nantuc.Compiler/README.md) |
| `Nantuc.VmApplication` | `VmHost`, `DeviceContext`, `VmEmulator` (`TryRegisterDevice`/`TryGetDeviceContext`), `VmHostProject`, `CompilationResult`, `DeviceSpec` | [README](src/Nantuc.VmApplication/README.md) |
| `Nantuc.VmApplication.Extensions` | Disassembler, `Debugger`, `SynchronousIOStream`/`QueuedIOStream`, `Libraries`, `RunAndKeep`/`RunOnce` | [README](src/Nantuc.VmApplication.Extension/README.md) |
| `Nantuc.CLI` | CLI `nantuc`: `compile`, `run`, `disasm`, `lib`, `help`; installed as a .NET global tool | [README](src/Nantuc.CLI/README.md) |

**Dependencies (bottom-up):** `Common` -> `Contracts` -> `Diagnostics` -> `Kernel` -> `Compiler` -> `VmApplication` -> `VmApplication.Extensions` -> `Nantuc.CLI`.

**What to install for your scenario:**

```bash
# Run a Nantuc C program (the rest will be pulled in transitively)
dotnet add package Nantuc.VmApplication
dotnet add package Nantuc.VmApplication.Extensions

# Compiler only, without the runtime (no unsafe / NativeMemory)
dotnet add package Nantuc.Compiler
dotnet add package Nantuc.Diagnostics

# Your own device (implement IPortController)
dotnet add package Nantuc.Contracts
dotnet add package Nantuc.Kernel

# CLI as a .NET global tool
dotnet tool install --global Nantuc.CLI
nantuc help
```

> `Nantuc.Common`, `Nantuc.Contracts`, `Nantuc.Diagnostics` do not pull in `unsafe`/`NativeMemory`/`Regex` - they can be used in WAsm/AOT projects and in environments where `unsafe` is prohibited.

## Requirements

- **.NET 10 SDK** (all projects target `net10.0`).
- **C# 14**: `extension` blocks, `[InlineArray]`, `params ReadOnlySpan`, `field` keyword, `FrozenDictionary`/`FrozenSet`, primary constructors.
- **Windows / Linux / macOS / AoT** (other platforms have not been tested, but Nantuc is not tied to a specific platform).
- **WAsm**: `Common`/`Contracts`/`Diagnostics` are fully WAsm-safe; `Compiler`, `Kernel`, `Extensions`, `Benchmarks`, `CLI` have limitations (blocking calls, linear memory limits, single-threaded browser). A working WAsm example - **`Nantuc.Samples.InWeb`** (Blazor WebAssembly): `VmHost` + `AsyncDeviceContext` + `MonochromeMonitor` + `SnakeCommander` + JS Interop. For WAsm, `Thread`/`Console.ReadKey`/`Halt+WakeProcessor` are not used - instead, `RunStepMode`+`BatchStep` and cooperative yield through a port.

## Build and run

```bash
# Build everything
dotnet build Nantuc.slnx -c Release

# Hello world
dotnet run --project Nantuc.Samples.Minimal -c Release

# Snake (controls: arrows, Q/Escape - exit)
dotnet run --project Nantuc.Samples.Scratch -c Release -snake 150

# Allocator test (default in Samples.Scratch)
dotnet run --project Nantuc.Samples.Scratch -c Release

# Snake + universal Nantuc C runner in the browser (Blazor WebAssembly)
# after startup open http://localhost:5xxx/  (runner) or http://localhost:5xxx/snake  (game)
dotnet run --project Nantuc.Samples.InWeb -c Release
# or
dotnet watch run --project Nantuc.Samples.InWeb

# CLI locally (without installing as a global tool)
dotnet run --project src/Nantuc.CLI -c Release -- compile -s ./bin -o
dotnet run --project src/Nantuc.CLI -c Release -- run -p ./bin/program.bin -l 100000 -t

# Manual benchmark (results in bin/.../logs/result_Benchmark_Logs_{ts}.txt)
dotnet run --project Nantuc.Benchmarks -c Release

# BenchmarkDotNet (a full run takes a long time; filter by cases)
dotnet run --project Nantuc.Benchmarks.BenchmarkDotNet -c Release -- --filter *Call* *Memory*
```

BenchmarkDotNet artifacts are in `BenchmarkDotNet.Artifacts/`. The IDE profile `Game` is from `launchSettings.json`. For `Nantuc.Samples.InWeb`, use `dotnet publish` (you get a static site; `wwwroot` can be served by any static server).

## Examples

| Example | What it shows | README |
|---|---|---|
| `Nantuc.Samples.Minimal` | Hello world, `TryRegisterDevice` + `TryGetDeviceContext` + `ProcessorResult`, ports `0x10`/`0x12`, `QueuedIOStream` | [README](samples/Nantuc.Samples.Minimal/README.md) |
| `Nantuc.Samples.Scratch` | `SnakeGameOnNantuc`, `MonochromeMonitor` (32×16), HALT/WAKE loop, ANSI rendering; allocator test (`Libraries.alloc_nc`) | [README](samples/Nantuc.Samples.Scratch/README.md) |
| `Nantuc.Samples.InWeb` | **[Live Demo](https://romanype.github.io/Nantuc/)** (Blazor WebAssembly AOT): `/` - compile and run Nantuc C in the browser (UART, syntax highlighting), `/snake` - snake on `<canvas>` (`RunStepMode + BatchStep`, `SnakeCommander`, `MonochromeMonitor`, JS Interop, double frame buffering) | [README](samples/Nantuc.Samples.InWeb/README.md) |
| `Nantuc.Benchmarks` | Manual benchmark of 14 Nantuc C cases: MIPS, stability, percentiles, CV, JIT-impact | [README](benchmarks/Nantuc.Benchmarks/README.md) |
| `Nantuc.Benchmarks.BenchmarkDotNet` | BenchmarkDotNet benchmark of 14 Nantuc C cases: time, allocations, statistics, artifacts | [README](benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/README.md) |
| `OtherLangs` | Comparison with 10 other languages on the same 14 Nantuc C cases: separate process, separate runner, summary `results.json`/`results.csv` | [README](benchmarks/OtherLangs/README.md) |
| `Nantuc.CLI` | `nantuc`: `compile`/`run`/`disasm`/`lib`/`help`, installation as a .NET global tool | [README](src/Nantuc.CLI/README.md) |

Additional examples (full cycle with diagnostics, step-by-step debugging, custom optimization, Pause/Resume) - in the READMEs of the corresponding modules (`VmApplication`, `VmApplication.Extensions`, `CLI`).

## Metrics & Quality
- **Test Coverage (xUnit):** **~700 automated tests** across two projects (`Nantuc.Tests` - 714, `Nantuc.CLI.Tests` - 44):
  - **Compiler:** `const`-correctness checks, operators, type casts, pointers, control flow, function pointers, structs, arrays, overflows, ABI/register allocation, inline asm with operands, and comprehensive standard-library-like checks.
  - **Diagnostics:** error message providers (`ErrorCode` cases + direct checks), AOT-safe diagnostic data, exception handling, and compiler error checks.
  - **VM & Host:** memory isolation and security (`VmSecurityTests`), protection against unsafe opcodes (`UnsafeOpCodeTests`), the `HALT/WAKE` cycle, VM reuse, and language specification drift checks.
  - **Kernel:** processor execution, flags and branches, stack/`CALL`/`RET`, faults, snapshots, checked RAM access, port bus, device registry, `Dispose` contracts, and nanasm byte-parity.
  - **Utilities & CLI:** virtual file system (`RamFileServiceTests`) and end-to-end CLI command tests.
  - **Compliance Checks:** ensuring all system `enum` elements have their corresponding `MaxValue` and `AsText`.
- Full metrics table - [docs/METRICS.md](docs/METRICS.md).

**In progress / plans:**
- JIT compiler in C/C++ (separate project).
- **Debugger:** frame pointer in `Processor` for exact `GetCallStack`, `Debugger.Reset()`/`Reload()`, UI panel for the IDE (via the `Stopped` event).
- **CLI:** interactive REPL mode, project configuration file instead of flags for each command.
- More details - [ROADMAP.md](ROADMAP.md)

## Contributing

The project is open to issues and pull requests.

- **Found a bug** - issue with a minimal example (Nantuc C/nanasm + expected/actual behavior).
- **Want a feature** - issue describing the scenario (what you are doing, what is blocking you).
- **Change** - fork -> branch -> PR. For large changes, start with an issue (discuss the design).
- **Style**: follow the style of neighboring files; `Nullable=enable`, `ImplicitUsings=enable`; `unsafe` - only in `Nantuc.Kernel`.

Before a PR:

```bash
dotnet build Nantuc.slnx -c Release
dotnet test -c Release
```

## License

See [`LICENSE`](LICENSE) in the repository root.

## Links

- GitHub: [RomanyPe/Nantuc](https://github.com/RomanyPe/Nantuc)
- Author's NuGet profile: [nuget.org/profiles/RomanyPe](https://www.nuget.org/profiles/RomanyPe)
- Live Demo (`Nantuc.Samples.InWeb`): [romanype.github.io/Nantuc](https://romanype.github.io/Nantuc/) - interactive showcase of the project's capabilities and an example of full WAsm/AOT compatibility in the browser
- Changelog: [`CHANGELOG.md`](CHANGELOG.md)
- Bytecode specification: [`docs/bytecode.md`](docs/bytecode.md)
- Error code reference: [`docs/error-codes.md`](docs/error-codes.md)
- Metrics: [`docs/METRICS.md`](docs/METRICS.md) and separate metrics for each module [`docs/Metrics`](docs/Metrics)
- Built-in Nantuc C/nanasm libraries: [`src/Nantuc.VmApplication.Extension/STDLIBRARIES.md`](src/Nantuc.VmApplication.Extension/STDLIBRARIES.md)
- CLI: [`src/Nantuc.CLI/README.md`](src/Nantuc.CLI/README.md)
- Comparison with other languages (OtherLangs): [`benchmarks/OtherLangs/README.md`](benchmarks/OtherLangs/README.md)
- Sample READMEs: [`samples/Nantuc.Samples.Minimal/README.md`](samples/Nantuc.Samples.Minimal/README.md), [`samples/Nantuc.Samples.Scratch/README.md`](samples/Nantuc.Samples.Scratch/README.md), [`samples/Nantuc.Samples.InWeb/README.md`](samples/Nantuc.Samples.InWeb/README.md)
- Module READMEs: see the "README" column in the [Modules and NuGet](#modules-and-nuget) section
