# Nantuc.Samples.InWeb - README

[Русская версия](README.ru.md)

> A demo module of the Nantuc platform, built as a **Blazor WebAssembly** application and running **in the browser**. It contains two pages: `/` - a multi-file editor and universal runner for Nantuc C/Nanasm programs (compilation, disassembly and execution in WAsm, separate compiler and VM outputs, live UART output, registers) and `/snake` - an interactive "Snake" game with a monochrome 32×16 monitor, controlled by keyboard arrows or the on-screen D-pad.
> Depends on `[Nantuc.VmApplication.Extensions](../../src/Nantuc.VmApplication.Extension/README.md)` (transitively - `VmApplication`, `Compiler`, `Kernel`).
> Related to the console sample: [`Nantuc.Samples.Scratch`](../Nantuc.Samples.Scratch/README.md) - the same snake "engine", but without a browser.
> [← Root](../../README.md), [VmApplication](../../src/Nantuc.VmApplication/README.md), [Extensions](../../src/Nantuc.VmApplication.Extension/README.md), [Compiler](../../src/Nantuc.Compiler/README.md), [Kernel](../../src/Nantuc.Kernel/README.md)

> [!IMPORTANT]
> The project builds with `<WasmEnableThreads>false</WasmEnableThreads>` and runs without a separate multithreaded WAsm runtime. Both pages use the asynchronous CPU context `AsyncDeviceContext`: `Home.razor` calls `TryRegisterAsyncDevice` / `TryGetAsyncDeviceContext` and then `await vm.Run(launchOptions)`; `Snake.razor` calls `RegisterAsyncDevice` / `GetAsyncDeviceContext` and drives the CPU via `RunStepMode` / `await BatchStep(...)`. The port devices remain synchronous: `SynchronousIOStream` in `Home.razor`, `MonochromeMonitor` and `SnakeCommander` in `Snake.razor`.
> ```xml
> <PropertyGroup>
>   <WasmEnableThreads>false</WasmEnableThreads>
> </PropertyGroup>
> ```

## Contents
- [About this module](#about-this-module)
- [Local project tree](#local-project-tree)
- [API](#api)
- [API examples](#api-examples)
- [How close the module is to the user](#how-close-the-module-is-to-the-user)
- [Special information](#special-information)
- [What to fix](#what-to-fix)

## About this module

`Nantuc.Samples.InWeb` is **two independent scenarios in one WAsm build**, each on its own Blazor page:

1. **`/` (`Pages/Home.razor`) - "Nantuc VM in the browser".** A multi-file editor and universal runner for Nantuc C and Nanasm:
   - the left "Файлы" panel lists user files and their `main` role; it supports creating/deleting files and "Сделать main" (a main file becomes `SaveFileProject`, the rest become `SaveFileInclude`); built-in libraries are written to the project but are not shown in the list;
   - the editor overlays a transparent `<textarea>` on a highlighted `<pre>`, inserts four spaces on `Tab`, and selects the highlighting profile by extension (`.nanasm` or Nantuc C);
   - the right panel sets `Start Address (hex)`, `Step Limit` and `Show Timer`; the buttons are "Скомпилировать и запустить", "Дизассемблировать" and a disabled "Debug (в разработке)" placeholder;
   - the bottom has two separate outputs - "Вывод компилятора" and "Вывод ВМ (UART/console)"; after a run it also shows a register table and an `exit-info` line.

   When "Скомпилировать и запустить" is pressed:
   - `VmHostFactory.CreateDefault()`;
   - built-in libraries are saved as includes first: `io.nanasm`, `print.nc`, `alloc.nc`, `bitops.nc`, `heap.nanasm`, `imath.nc`, `ovf.nc`;
   - user files are saved after them (so a user file can override a built-in one): the first file marked `main` - or the first file if none is marked - becomes `SaveFileProject`, all other files become `SaveFileInclude`;
   - `host.Project.Compile(baseAddress: startAddress, optimize: false)` returns a `CompilationResult` directly;
   - on `sector 0`, `TryRegisterAsyncDevice` registers the CPU (`DeviceSpec.Create(RamSize.MB16, name: "ConsoleVM")`); on `sector 1`, `TryRegisterDevice` registers `SynchronousIOStream` over `LiveTextWriter` with `PortCharEncoding.Utf16` - UART/console;
   - `TryGetAsyncDeviceContext` obtains the context, `TryLoadProgram(..., loadAddress: startAddress, ...)` loads the program, and `await vm.Run(launchOptions)` runs it with `StartAddress`, optional `StepLimit` and `ShowTimer`;
   - while the VM runs, `PumpUiAsync` copies a thread-safe `LiveTextWriter.Snapshot()` into the VM output about every 80 ms; after completion the final UART snapshot, optional `VM fault: ...` line, register snapshot and `exit-info` are shown;
   - the `ProcessorResult` returned by `Run` contains `Fault`, `Elapsed` and `Steps`; `steps` and `elapsed` are added to `exit-info` when `ShowTimer` is enabled.

   "Дизассемблировать" compiles the same files with `optimize: false` and prints `compilation.DisassembleToString()` into the compiler output; no VM is created. Thus the runner demonstrates **asynchronous continuous execution** (`await vm.Run`) with live UI output and diagnostics, in contrast to the snake's manual step mode.

2. **`/snake` (`Pages/Snake.razor`) - "Snake" in the browser.** A full-fledged game:
   - the CPU/VM on `sector 0` is registered via `RegisterAsyncDevice` and works through `AsyncDeviceContext`;
   - `MonochromeMonitor` 32×16 on `sector 1`, `SnakeCommander` on `sector 2`;
   - `CompileToIR(0, optimize: false)` compiles `LibCode.snake_nc` (with `monitor.nanasm` and `commander.nanasm`);
   - `_ctx.RunStepMode(startAddress: 0)` - the VM is switched into **step mode** (not `Run()`), because the game works cooperatively;
   - the game loop `GameLoopAsync` - an `async` loop with `Task.Delay`, `FixedDtMs = 150`, `FrameBudgetMs = 8`, `StepChunk = 1000`, `MaxStepsPerTick = 200_000`;
   - every 150 ms: `_commander.SignalTick()` -> `await _ctx.BatchStep(StepChunk)` in a loop -> `_commander.ConsumeYielded()` -> `break`;
   - the frame (`CMD_FLUSH` in the monitor) is copied into `_frameBuffer` (`OnFrameProduced`), then passed to `snake.js` via `IJSRuntime`, and drawn on `<canvas>`;
   - input: `@onkeydown` on `div[tabindex=0]` or the on-screen D-pad -> `EnqueueInput` -> `ConcurrentQueue<byte>` -> `_commander.SetInput(code)`;
   - Game Over: a 900 ms overlay, then `_showGameOver = false` (but see [What to fix, item 4](#what-to-fix)).

   In this version, `snake_nc` **does not use `Halt()`** - waiting for a tick is implemented via busy-poll `CmdWaitTick()` through `SnakeCommander.ReadPort(R_TICK_READY)`. This is a fundamental difference from `Nantuc.Samples.Scratch`: there `Halt()` + `WakeProcessor`, here - a cooperative pause through the port.

**How to run (WAsm):**

```bash
# from the project directory
dotnet run
# open http://localhost:5227/        - Home
# open http://localhost:5227/snake   - Snake
```

`dotnet publish` builds Release (with `RunAOTCompilation=true`) and produces a static site - `publish/wwwroot` can be served by a static server. `index.html` uses `<base href="/" />`; when hosting from a subpath, the base must be adjusted.

**How to run (dev-loop):** `dotnet watch run` - rebuild on changes to `.razor`/`.cs` (including `LibCode.cs`) and static assets.

**What the module demonstrates:**
- how to integrate `VmApplication` into the browser with the asynchronous CPU context and without `Console` or `Thread.Sleep`;
- the continuous pattern `TryRegisterAsyncDevice` / `TryGetAsyncDeviceContext` + `await vm.Run(launchOptions)` with live UART output, `ProcessorResult` diagnostics, registers and disassembly (`Home.razor`);
- the pattern **RunStepMode + `await BatchStep` + cooperative yield through a port** - the VM itself says "I've rendered a frame, wake me on the next tick" (`Snake.razor`);
- a multi-file Nantuc C/Nanasm editor with extension-based syntax highlighting using the `VmHostProject` regex facade;
- integration with **JS Interop** (`snake.js` + `<canvas>`) - the VM knows nothing about `CanvasRenderingContext2D`, the monitor returns `byte[]`, and JS draws it;
- two approaches to input: **Blazor keyboard/pointer events** (Snake) vs **text editor** (Home);
- the safe `TryRegisterAsyncDevice` / `TryGetAsyncDeviceContext` / `TryRegisterDevice` API in `Home.razor`; in `Snake.razor` for the CPU, `RegisterAsyncDevice` + `GetAsyncDeviceContext` is used, and for monitor/commander - `RegisterDevice` (see [What to fix](#what-to-fix)).

## Local project tree

Namespace `Nantuc.Samples.InWeb` (all page classes are in `Nantuc.Samples.InWeb.Pages`, files physically reside in `Pages/`).

```
Nantuc.Samples.InWeb/
├── Nantuc.Samples.InWeb.csproj       # net11.0, Blazor WebAssembly 11.0.1, ref -> VmApplication.Extensions; AOT only in Release
├── Program.cs                        # WAsm entry point: CreateDefault + RootComponents
├── App.razor                         # Router: Found / NotFound
├── _Imports.razor                    # @using Microsoft.AspNetCore.Components.Web
├── Pages/
│   ├── Home.razor                    # multi-file editor: compile/run/disassemble, launch options, outputs, registers
│   ├── Home.razor.css                # scoped dark layout, splitters, outputs, register table
│   ├── Snake.razor                   # game: AsyncDeviceContext, step mode, JS canvas, input, game over
│   ├── LibCode.cs                    # const string: monitor_nanasm, commander_nanasm, snake_nc
│   ├── SnakeCommander.cs             # PortControlBase: tick/input/yield/gameover/score
│   └── MonochromeMonitor.cs          # PortControlBase: 32×16 framebuffer, 7 ports
├── Properties/
│   └── launchSettings.json            # http profile: http://localhost:5227; https profile also has 7259
└── wwwroot/
    ├── index.html                    # Blazor WAsm template, loading-progress, initNantucSplitters JS
    ├── css/app.css                   # global base, loading-progress/error UI and responsive rules
    └── js/snake.js                   # draw(canvas, b64, w, h) -> Canvas 2D (null guard for canvas/b64)
```

Organization notes:
- `MonochromeMonitor` and `SnakeCommander` are almost copies of `Nantuc.Samples.Scratch`, but with a refined contract (see below). The logic is almost the same - this is deliberate duplication so that the samples are independent.
- `LibCode.snake_nc` in InWeb **differs significantly** from Scratch: `Halt()` is replaced by `CmdWaitTick()`, `commander_nanasm` is added, `CmdSetScore`/`CmdGameOver`/`CmdYield` are added, and death "right inside `tick()`" is removed (instead of `resetGame` from `tick`, `1` is returned, and `main` decides what to do).
- `wwwroot/index.html` - the Blazor-WAsm template with loading-progress (the variables `--blazor-load-percentage` and `--blazor-load-percentage-text` are set by the boot script `_framework/blazor.webassembly.js`), the scoped bundle `Nantuc.Samples.InWeb.styles.css`, `css/app.css`, and an inline `initNantucSplitters` script that drags `[data-resize]` handles by changing CSS variables `--left-w`, `--right-w`, `--main-h`, `--reg-h`.
- `Pages/LibCode.cs` contains **three** sources: `monitor_nanasm`, `commander_nanasm`, `snake_nc` - as in Scratch, but `input_nanasm`/`halt_nanasm` are absent (their role is performed by `commander_nanasm`).
- `wwwroot/css/app.css` and `Pages/Home.razor.css` overlap in the Home editor styling; the scoped `Home.razor.css` carries the dark variables/layout, splitters, outputs and register table, while `app.css` has global base, loading/error UI and responsive rules.

## API

There is no public API - this is a WAsm application (`OutputType=Exe`, `Microsoft.NET.Sdk.BlazorWebAssembly`).

### `Program.cs` - WAsm entry point

```csharp
var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
await builder.Build().RunAsync();
```

Standard. No custom logic - all of it is on the pages.

### `Pages/Home.razor` - multi-file editor and universal VM runner

Page `@page "/"`, injects `IJSRuntime JS`. State and UI:

| Area | Members | Purpose |
|---|---|---|
| Files | `Files`, `SelectedFile`, `ShowNewFileInput`, `NewFileName` | user-file list, selection and the new-file form; nested `EditorFile` stores `Name`, `Content`, `IsMain` |
| Editor | `CurrentContent`, `HighlightedCode` | two-way `oninput` binding of the selected file; computed highlighted HTML inserted as `MarkupString` |
| Outputs | `CompilerOutput`, `VmOutput`, `HasCompilerError`, `HasVmError`, `IsBusy` | two independent `<pre>` panels, their error colors and the busy lock for run/disassemble |
| Diagnostics | `Registers` (`SnapshotRegisters?`), `ExitInfo` | register table after a run and the `exit-info` line |
| Launch options | `StartAddressText = "0x0"`, `StepLimitText = ""`, `ShowTimer = false` | values passed to `LaunchOptions` |

`OnInitialized` creates only `main.nc` (marked `main`) with `#include "print.nc"` / `print("Hello world from WAsm!")`; built-in libraries are not listed. The sidebar adds a non-main file through the form (`Enter` = create, `Escape` = cancel); empty and case-insensitively duplicate names are ignored. A new file is empty and is not `main` until "Сделать main" is pressed, which clears `IsMain` on the other files. Only a non-main file can be deleted; if the selected file is deleted, the first file is selected. Files exist only in the component's memory. The editor has an event-driven overlay: `<textarea id="codeEditor">` is transparent over `<pre id="codeHighlight">`, scrolling is synchronized by inline JS, and `Tab` inserts four spaces. The `.nanasm` suffix (case-insensitive) selects the Nanasm profile; every other suffix selects Nantuc C. `OnAfterRenderAsync(firstRender)` calls `initNantucSplitters("editorPage")`, which enables dragging the file/options/output/register separators.

`TryParseStartAddress` strips an optional `0x`, treats an empty string as address `0`, and otherwise parses hexadecimal (`ulong`). `TryParseStepLimit` treats an empty string as no limit (`null`) and accepts only a positive decimal `long`. The same `startAddress` is passed to `Compile(baseAddress: ...)`, `TryLoadProgram(..., loadAddress: ...)`, and `new LaunchOptions(startAddress, stepLimit, ShowTimer)`.

The core pipeline (`ExecutePipelineAsync`, shortened to the main calls):

```csharp
using var host = VmHostFactory.CreateDefault();
host.Project.SaveFileInclude("io.nanasm", Libraries.io_nanasm);
host.Project.SaveFileInclude("print.nc", Libraries.print_nc);
host.Project.SaveFileInclude("alloc.nc", Libraries.alloc_nc);
host.Project.SaveFileInclude("bitops.nc", Libraries.bitops_nc);
host.Project.SaveFileInclude("heap.nanasm", Libraries.heap_nanasm);
host.Project.SaveFileInclude("imath.nc", Libraries.imath_nc);
host.Project.SaveFileInclude("ovf.nc", Libraries.ovf_nc);

var projectFile = Files.FirstOrDefault(f => f.IsMain) ?? Files.FirstOrDefault();
foreach (var file in Files)
{
    if (ReferenceEquals(file, projectFile))
        host.Project.SaveFileProject(file.Name, file.Content);
    else
        host.Project.SaveFileInclude(file.Name, file.Content);
}

var compilation = host.Project.Compile(baseAddress: startAddress, optimize: false);
if (!compilation.Success)
{
    var errors = compilation.Errors is { Count: > 0 }
        ? string.Join(Environment.NewLine, compilation.Errors)
        : "(ошибки не указаны)";
    return new PipelineResult(
        $"[ERROR] Компиляция не удалась:{Environment.NewLine}{errors}", "", true, false, null, null);
}
if (disassemble)
{
    return new PipelineResult(compilation.DisassembleToString(), "", false, false, null, null);
}

var vmState = host.Emulator.TryRegisterAsyncDevice(
    DeviceSpec.Create(RamSize.MB16, name: "ConsoleVM"), sector: 0, out int vmId);
if (vmState != IdState.Valid)
    return new PipelineResult($"[ERROR] register vm: {vmState.AsText}", "", true, false, null, null);

using var live = new LiveTextWriter();
var uartState = host.Emulator.TryRegisterDevice(
    new SynchronousIOStream(live, PortCharEncoding.Utf16), name: "console", sector: 1, out _);
if (uartState != IdState.Valid)
    return new PipelineResult($"[ERROR] register uart: {uartState.AsText}", "", true, false, null, null);

if (!host.Emulator.TryGetAsyncDeviceContext(vmId, out var vm))
    return new PipelineResult("[ERROR] Не удалось получить контекст ВМ.", "", true, false, null, null);
if (!vm.TryLoadProgram(compilation.Program!, loadAddress: startAddress, out var error))
    return new PipelineResult($"[ERROR] {error}", "", true, false, null, null);

using var pumpCts = new CancellationTokenSource();
var pumpTask = PumpUiAsync(live, pumpCts.Token);
ProcessorResult result;
try { result = await vm.Run(launchOptions); }
finally
{
    pumpCts.Cancel();
    try { await pumpTask; } catch (OperationCanceledException) { }
    VmOutput = live.Snapshot();
}
// далее: GetRegistersSnapshot(), BuildExitInfo(), сборка VmOutput с fault/UART
```

Features:
- **Compilation API:** `host.Project.Compile(baseAddress, optimize)` (extension from `Nantuc.VmApplication.Extensions.Host`) returns `CompilationResult` directly, without the old `CompileToIR(...).Build()` step. The sample passes `optimize: false` for both run and disassembly because ready-made optimizers are currently absent; the flag is reserved for future use.
- **Current launch/result API:** `LaunchOptions(StartAddress, StepLimit, ShowTimer)` is a readonly record struct. `Run` (and `DebugRun`) now return `ProcessorResult` = `(ProcessorFault Fault, TimeSpan Elapsed, long Steps)`. `Elapsed` is measured only when `ShowTimer` is enabled, while `Steps` is returned by the counter. The old `TimeSimulationResult` and the `OnLaunch`/`OnEnd` callbacks are gone from `LaunchOptions`/`DebugRun`/context methods; `Home.razor` recognizes the fault via `result.Fault.Status != BiosStatus.EndProgram` and the IP via `result.Fault.InstructionPointer`.
- **Async CPU, synchronous UART:** `TryRegisterAsyncDevice` / `TryGetAsyncDeviceContext` obtain an `AsyncDeviceContext`; `await vm.Run(launchOptions)` uses the continuous asynchronous runner. `SynchronousIOStream(live, PortCharEncoding.Utf16)` writes 16-bit characters from `print` into `LiveTextWriter` (a nested thread-safe `TextWriter` using `StringBuilder` + `lock`). `PumpUiAsync` waits 80 ms, takes `Snapshot()` and posts it with `InvokeAsync` to `VmOutput` until cancellation; the final snapshot is taken in `finally`. This is cooperative on the Blazor UI thread, not a background VM thread.
- **Separate outputs:** on a successful compile, `CompilerOutput = "Компиляция успешна."`. A VM fault (`result.Fault.Status != BiosStatus.EndProgram`) adds `VM fault: ... at IP=0x...` to the VM output and sets `HasVmError`; UART text is appended after it. An exception from `Run` becomes `VM error: ...` with `HasVmError`; if there is no UART text and no fault, the VM output is `(пустой вывод)`. `HasCompilerError`/`HasVmError` are set explicitly, not inferred from the text prefix; `IsBusy` is cleared in `finally`.
- **Registers and `exit-info`:** after `Run`, `GetRegistersSnapshot()` is called inside `try/catch`; the sidebar table enumerates `SnapshotRegisters.Enumerate()` and renders `regType.AsText` plus `0x@(regValue.ToString("X16"))`. `BuildExitInfo` outputs `r0 = 0x... (...)` when registers are available, then `status: <BiosStatus.AsText>`, adds `IP: 0x...` only for a non-`EndProgram` status, and appends `steps: <long>` and `elapsed: <F2> ms` only when `ShowTimer` is true. `Registers` and `ExitInfo` are cleared at the start of each run/disassembly.
- **Disassembly:** `DisassembleAsync` uses the same file/compile pipeline with `optimize: false`, `launchOptions: null`, `runVm: false`, `disassemble: true`; it prints `compilation.DisassembleToString()` into the compiler output and never registers a VM. It validates files and `StartAddress` (not `StepLimit`). The VM panel remains text saying the VM was not run.
- **Debug placeholder:** the "Debug (в разработке)" button is always `disabled`; `DebugRun`/`RunStepMode`/`StepDebug` are not wired into Home.
- `IdState.Valid`/`IdState.AsText` and other `AsText` helpers render diagnostics; `GetRegistersSnapshot`, `TryLoadProgram` and `Run` failures are handled without leaving `IsBusy` set.

**Syntax highlighting.** Two compiled regexes are selected by file suffix:

- `NantucCRegex` groups: `comment` (`//...` and `/*...*/`), `string`, `directive` (`#include`), `control` (`VmHostProject.NantucCControlFlow`), `keyword` (`VmHostProject.NantucCKeyword`), `type` (`VmHostProject.NantucCTypeAndStorage`), `method` (identifier before `(`), `number` (hex, binary, decimal). Colors: comment `#6a9955`, string `#ce9178`, directive/control `#c586c0`, keyword `#569cd6`, type `#4ec9b0`, method `#dcdcaa`, number `#b5cea8`.
- `NanasmRegex` groups: `comment` (`//...`), `string`, `directive` (`VmHostProject.NanasmDirectives`), `mnemonic` (`VmHostProject.NanasmMnemonics`), `opcodesize` (`VmHostProject.NanasmOpCodeSizes`), `register` (`VmHostProject.AsmRegisters`), `number`. Mnemonics are `#569cd6` bold, opcode sizes `#4ec9b0`, registers `#9cdcfe`; there is no separate call/method group in this profile. The group is named `opcodesize` (no hyphen) because `(?<opcode-size>...)` is a balanced-group expression in .NET.

`HighlightedCode` runs the selected regex over `SelectedFile.Content`, `WebUtility.HtmlEncode`s both gaps and matches, wraps colored matches in `<span style="color:...">`, and appends a space for a trailing newline. It is recomputed on each render. The library facade used by the sample is `VmHostProject.NantucCKeyword`, `NantucCControlFlow`, `NantucCTypeAndStorage`, `NanasmMnemonics`, `NanasmOpCodeSizes`, `NanasmDirectives`, and `AsmRegisters`; `NanasmDirectives` contains unescaped dots and can produce occasional false matches.

### `Pages/Snake.razor` - the game

Page `@page "/snake"`, `@implements IAsyncDisposable`, `@inject IJSRuntime JS`. Additionally, `@using Nantuc.VmApplication.Extensions.AsyncDeviceExtensions` is included.

The markup renders a "Перейти назад" link to `./`, the 32×16 `<canvas>` (backing size 640×320) with a `GAME OVER` overlay, **Start**/**Stop** buttons (disabled according to `_running`), status and score, and an on-screen D-pad made of four buttons. The D-pad buttons are disabled while `!_running` and call `EnqueueInput` with the same codes as the keyboard; the wrapper `div[tabindex="0"]` handles keydown and receives focus.

Constants:

| Name | Value | Meaning |
|---|---|---|
| `W`, `H`, `Cell` | `32`, `16`, `20` | field and cell size (canvas 640×320) |
| `FixedDtMs` | `150` | snake tick period (6–7 FPS) |
| `FrameBudgetMs` | `8` | time budget per game loop iteration |
| `StepChunk` | `1000` | instructions per one `BatchStep` |
| `MaxStepsPerTick` | `200_000` | safeguard against VM hang |

State fields:
- `_canvas`, `_focusHost` - `ElementReference` for JS and focus;
- `_js` - `IJSObjectReference` to `./js/snake.js`;
- `_host`, `_ctx` (`AsyncDeviceContext?`), `_monitor`, `_commander` - host and devices;
- `_cts`, `_loopTask` - game loop lifecycle;
- `_input` - `ConcurrentQueue<byte>` for key presses;
- `_frameBuffer`, `_hasNewFrame` - double frame buffering;
- `_score`, `_status`, `_running`, `_showGameOver`, `_disposed`.

`StartAsync`:
1. `_host = VmHostFactory.CreateDefault()`.
2. `SaveFileProject("snake.nc", LibCode.snake_nc)` and `SaveFileInclude` for `monitor.nanasm` and `commander.nanasm`.
3. `_frameBuffer = new byte[W*H]`, `_monitor = new MonochromeMonitor(W, H, OnFrameProduced)`, `_commander = new SnakeCommander()`.
4. `RegisterAsyncDevice(DeviceSpec.Create(ramSize: RamSize.MB16, name: "SnakeVM"), sector: 0)` - CPU/VM; `RegisterDevice(_monitor, name: "monitor", sector: 1)`, `RegisterDevice(_commander, name: "commander", sector: 2)`; `_ctx = GetAsyncDeviceContext(cpuId)` with a `null` check.
   The **non-`Try*` API** is used for CPU registration, and the old `RegisterDevice` for monitor/commander, see [What to fix, item 2](#what-to-fix).
5. `CompileToIR(baseAddress: 0, optimize: false).Build()`; on error - `_status = "Compile: ..."` with the `e.Message` strings joined by ` | `.
6. `TryLoadProgram`; on error - `_status = "Load: ..."`.
7. **`_ctx.RunStepMode(startAddress: 0)`** - switches the CPU into step mode; instructions are executed only via `BatchStep`.
8. `_running = true; _score = 0; _showGameOver = false;`, drains stale input, then `_cts = new CancellationTokenSource(); _loopTask = GameLoopAsync(_cts.Token);`.
9. Sets status `"Running - стрелки/кнопки, Q - стоп"`, requests a render, and awaits `_focusHost.FocusAsync()` for the keyboard.

`OnAfterRenderAsync(first)` imports `./js/snake.js` via `JS.InvokeAsync<IJSObjectReference>("import", ...)` into `_js`; a caught `JSException` is written to `Console.Error` (`Failed to load snake.js: ...`) and `_js` stays `null`.

`GameLoopAsync` - `Input -> Update -> FixedUpdate -> Render -> Sleep`:

```csharp
while (!ct.IsCancellationRequested && _running)
{
    long now = Environment.TickCount64;

    // 1. INPUT
    while (_input.TryDequeue(out byte key)) _commander!.SetInput(key);

    // 3. FIXED UPDATE
    if (now - lastTick >= (long)FixedDtMs)
    {
        lastTick = now;
        _commander!.SignalTick();

        int total = 0;
        while (total < MaxStepsPerTick && _running)
        {
            await _ctx!.BatchStep(StepChunk);
            total += StepChunk;
            if (_commander.ConsumeYielded()) break;   // VM said "frame is ready"
        }

        _score = _commander.Score;
        if (_commander.ConsumeGameOver())
        {
            _showGameOver = true;
            try { await Task.Delay(900, ct); } catch { break; }
            _showGameOver = false;
        }
    }

    // 4. RENDER
    if (_hasNewFrame && _js is not null && _frameBuffer is not null)
    {
        _hasNewFrame = false;
        string b64 = Convert.ToBase64String(_frameBuffer);
        await InvokeAsync(async () =>
        {
            try { await _js.InvokeVoidAsync("draw", _canvas, b64, W, H); }
            catch { /* component disposed */ }
            StateHasChanged();
        });
        lastFrame = now;
    }

    int sleep = Math.Max(1, FrameBudgetMs - (int)(Environment.TickCount64 - now));
    try { await Task.Delay(sleep, ct); }
    catch (OperationCanceledException) { break; }
}
```

`HandleKeyDown` - maps `e.Key` to the snake code (`ArrowUp=1`, `ArrowDown=2`, `ArrowLeft=3`, `ArrowRight=4`) and calls `EnqueueInput`; `q/Q/Escape` call `StopAsync`. The D-pad calls the same `EnqueueInput(1..4)`; `EnqueueInput` ignores input while `!_running`. `@onkeydown:preventDefault="true"` suppresses the default for **all** keys (see [What to fix, item 7](#what-to-fix)).

`OnFrameProduced(byte[] fb, int w, int h)` - a **synchronous** callback from `MonochromeMonitor.WritePort(REG_COMMAND, CMD_FLUSH)` (same thread). It copies `fb` into `_frameBuffer` and sets `_hasNewFrame = true`. This is the double buffering: the monitor passes its live `_fb` to the callback, `Snake.razor` copies it immediately, and the JS call reads `_frameBuffer` only after copying.

`StopAsync`:
- `_running = false`, cancels `_cts`, `await _loopTask`, `await _ctx.EndStepMode()`, `_host?.Dispose()`;
- resets fields and the input queue;
- `_status = "Stopped. Press Start."`.

`DisposeAsync` sets `_disposed = true`, calls `StopAsync()`, then disposes `_js` if it was loaded.

### `Pages/SnakeCommander.cs` - control port

```csharp
public sealed class SnakeCommander : PortControlBase
{
    // Read (VM reads)
    public const byte R_INPUT      = 0x00; // 0..4, auto-consume
    public const byte R_TICK_READY = 0x01; // 0|1, auto-consume

    // Write (VM writes)
    public const byte W_YIELD     = 0x00; // 1 = "frame is ready, control returned"
    public const byte W_GAME_OVER = 0x02;
    public const byte W_SCORE     = 0x03;

    public void SignalTick();
    public void SetInput(byte key);       // ignores key == 0
    public bool ConsumeYielded();         // true -> resets the flag
    public bool ConsumeGameOver();
    public int  Score { get; }

    public override byte ReadPort(ulong offset)  => ...;
    public override void WritePort(ulong offset, byte value) => ...;
    public override void WakeProcessor() { }
}
```

- Registered on `sector 2`. With the default `DevicePortSize.B16` (`PortsOnDevice = 16 = 0x10`) the base = `2 * 16 = 0x20`. Offsets `0x00..0x03` -> addresses `0x20..0x23` - matching `commander_nanasm`.
- `R_INPUT` and `W_YIELD` are the same offset `0x00`, but with **different directions** (read vs write). In `SnakeCommander` this is separated via `ReadPort`/`WritePort`.
- `SetInput` deliberately does not write `0` - "no press" and "no new press" are different states. Resetting `_pendingInput` happens **on read** of `R_INPUT` (`ConsumeInput`).
- `Score` is `int`, but `W_SCORE` is `byte`, so the score is effectively limited to `0..255` (see [What to fix, item 3](#what-to-fix)).

### `Pages/MonochromeMonitor.cs` - monochrome monitor

```csharp
public sealed class MonochromeMonitor : PortControlBase
{
    public const int REG_CURSOR_X = 0;
    public const int REG_CURSOR_Y = 1;
    public const int REG_PIXEL    = 2;
    public const int REG_COMMAND  = 3;
    public const int REG_WIDTH    = 4;
    public const int REG_HEIGHT   = 5;
    public const int REG_FRAME    = 6;

    public const byte CMD_CLEAR = 1;
    public const byte CMD_FIRL  = 2;
    public const byte CMD_FLUSH = 3;
    public const byte CMD_HOME  = 4;

    public MonochromeMonitor(int width, int height, Action<byte[], int, int>? renderer = null);
    public int Width  { get; }
    public int Height { get; }

    public override byte ReadPort(ulong offset)  => ...;
    public override void WritePort(ulong offset, byte value) => ...;
    public override void WakeProcessor() { }
}
```

- `width`/`height` - 1..255, otherwise `ArgumentOutOfRangeException`.
- Writes to `REG_CURSOR_X`/`REG_CURSOR_Y` clamp the cursor to `0..Width-1`/`0..Height-1`; `CMD_CLEAR` clears `_fb` and the cursor, `CMD_FIRL` fills `_fb` with the last `_pixel`, and `CMD_HOME` resets only the cursor.
- `WritePort(REG_PIXEL, value)` writes `value` into `_fb[_cy * Width + _cx]` and remembers `_pixel`.
- `WritePort(REG_COMMAND, CMD_FLUSH)` calls `_renderer(_fb, Width, Height)` - the callback receives the **live** `_fb`. In `Snake.razor`, `OnFrameProduced` **immediately copies** it into `_frameBuffer` (`Buffer.BlockCopy`), so `snake.js` no longer sees a race.
- `ReadPort(REG_FRAME)` - frame counter (incremented on `CMD_FLUSH`). `CMD_CLEAR` does **not** reset it.
- The ports are hard-wired to `sector 1` + `B16` (base `0x10`).

### `Pages/LibCode.cs` - sources for the snake

```csharp
public static class LibCode
{
    public const string monitor_nanasm;   // func_MonClear, func_MonFlush, func_MonPlot
    public const string commander_nanasm; // func_CmdWaitTick, CmdReadInput, CmdYield, CmdGameOver, CmdSetScore
    public const string snake_nc;      // #include monitor/commander + game
}
```

`monitor_nanasm` (ports via `0x10..0x13`):
- `MonClear` - `OUT 1` to `0x13` (`CMD_CLEAR`), `OUT 4` (`CMD_HOME`).
- `MonFlush` - `OUT 3` to `0x13` (`CMD_FLUSH`).
- `MonPlot(r0=x, r1=y, r2=v)` - `OUT r0, 0x10` (`REG_CURSOR_X`), `OUT r1, 0x11` (`REG_CURSOR_Y`), `OUT r2, 0x12` (`REG_PIXEL`).

`commander_nanasm` (ports via `0x20..0x23`):
- `CmdWaitTick` - busy-poll `IN 0x21` (`R_TICK_READY`) until `1`.
- `CmdReadInput` - `IN 0x20` (`R_INPUT`) - consume-on-read.
- `CmdYield` - `OUT 1 -> 0x20` (`W_YIELD`).
- `CmdGameOver` - `OUT 1 -> 0x22` (`W_GAME_OVER`).
- `CmdSetScore(r0)` - `OUT r0 -> 0x23` (`W_SCORE`).

`snake_nc` - the game:
- state (`sx[256]`, `sy[256]`, `slen`, `dir`, `foodX`, `foodY`, `rngState`) - in **globals** (legacy from the old `FunctionGenerator.GenerateFunction` bug, see `Nantuc.Samples.Scratch` [Special information](../Nantuc.Samples.Scratch/README.md#special-information));
- `rng()` - LCG `state * 1103515245 + 12345`;
- `spawnFood`, `resetGame`, `render` - almost as in Scratch;
- `tick()` - `CmdReadInput`, turn (with protection against reversal), step, **wrap around the 32×16 edges**, collision check; on death it does **not** call `resetGame`, it returns `1` (so that Blazor has time to show the frame);
- `main()` - `resetGame(); render(); CmdYield(); while(1) { CmdWaitTick(); if (tick()) { render(); CmdGameOver(); CmdYield(); resetGame(); } else { render(); CmdYield(); } }`.

Note: **there is no `Halt()`**; waiting for a tick is `CmdWaitTick()` via `R_TICK_READY`. This allows `BatchStep` not to "eat" the loop idly, but to stop on `ConsumeYielded`. See [Special information](#special-information).

### `wwwroot/js/snake.js` - frame rendering

```js
export function draw(canvas, b64, w, h) {
    if (!canvas || !b64) return;

    const bin = atob(b64);
    const ctx = canvas.getContext("2d");
    const cw = canvas.width / w;
    const ch = canvas.height / h;

    ctx.fillStyle = "#0a0a0a";
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    ctx.fillStyle = "#22ff44";
    for (let y = 0; y < h; y++) {
        const row = y * w;
        for (let x = 0; x < w; x++) {
            if (bin.charCodeAt(row + x) !== 0) {
                ctx.fillRect(x * cw + 1, y * ch + 1, cw - 2, ch - 2);
            }
        }
    }
}
```

- Returns early when `canvas` or `b64` is falsy. Otherwise accepts a base64-encoded `_frameBuffer` (512 bytes for 32×16), decodes it into the string `bin`, and draws 18×18 rectangles with a 1px inset.
- Does not keep a reference to the canvas between calls - the canvas is recreated by Blazor only on `@ref` rebuild, which is not done here.
- `atob` - a standard Web API, `charCodeAt` yields a `byte` (for 32×16 always `< 256`).

### `wwwroot/index.html` / `wwwroot/css/app.css` / `Pages/Home.razor.css`

- `index.html` is the WAsm template (`<html lang="ru">`, `<base href="/" />`) with loading-progress (`<svg class="loading-progress">` with two `<circle>`, `stroke-dasharray: calc(3.141 * var(--blazor-load-percentage) * 0.8)`) and `<div class="loading-progress-text">`; the text comes from `var(--blazor-load-percentage-text)`.
- It loads the scoped stylesheet `Nantuc.Samples.InWeb.styles.css` and the global `css/app.css`, has the usual `<link rel="preload" id="webassembly" />` placeholder and `<script src="_framework/blazor.webassembly#[.{fingerprint}].js"></script>`, and keeps `#blazor-error-ui` for unhandled Blazor exceptions.
- The inline script defines `window.initNantucSplitters(containerId)`: one delegated `pointerdown` handler per `#editorPage`, pointer capture on `[data-resize]`, and live updates of `--left-w` (140..480), `--right-w` (200..520), `--main-h` (260..900) and `--reg-h` (90..600). `Home.razor` calls it on the first render.
- `css/app.css` holds the global dark page base, Blazor loading/error UI and general/editor fallback and responsive rules. `Pages/Home.razor.css` is the scoped stylesheet with the Home CSS variables and dark layout/editor/splitters/outputs/register table; below 1000px the splitters are hidden and the grid becomes one column.

## API examples

**Run the WAsm demo:**

```bash
dotnet run
# then open http://localhost:5227/         - Home
# and http://localhost:5227/snake          - Snake
```

**Test Hello world on the `/` page:**

Default code:

```c
#include "print.nc"

void main() {
    print("Hello world from WAsm!");
}
```

Click "Скомпилировать и запустить" - `CompilerOutput` shows `Компиляция успешна.`, and `Hello world from WAsm!` appears in the "Вывод ВМ (UART/console)" panel. The UTF-16 string went through `print` -> `SynchronousIOStream` -> `LiveTextWriter` -> Blazor; the register table and `exit-info` appear after the run.

**Change the program on `/`:**

Replace with:

```c
#include "print.nc"

void main() {
    print("Nantuc in WAsm");
}
```

and click the button - you get `Nantuc in WAsm`.

**Play the snake:**

1. Open `/snake`, press **Start** - compilation of `snake_nc` begins, then `RunStepMode` and the game loop.
2. Controls: **arrows** (Up/Down/Left/Right) or the on-screen D-pad, exit - **Q** / **Escape** or **Stop**.
3. **Stop** - stops the VM (`await EndStepMode()`) and releases `_host`.
4. **Start** after Stop - a new `VmHost`, a new VM, score from 0.

**Add your own example of using the VM in the browser:**

Create `Pages/MyDemo.razor`:

```razor
@page "/my-demo"
@using Nantuc.Common
@using Nantuc.VmApplication
@using Nantuc.VmApplication.Emulator
@using Nantuc.VmApplication.Extensions.AsyncDeviceExtensions
@using Nantuc.VmApplication.Extensions.Emulator.IO
@using Nantuc.VmApplication.Extensions.Host
@using Nantuc.VmApplication.Extensions.StdLibraries

<button @onclick="RunAsync">Run</button>
<pre>@_out</pre>

@code {
    string _out = "";

    async Task RunAsync()
    {
        using var host = VmHostFactory.CreateDefault();
        host.Project.SaveFileProject("main.nc", "#include \"print.nc\"\nvoid main(){ print(\"hi\"); }");
        host.Project.SaveFileInclude("io.nanasm", Libraries.io_nanasm);
        host.Project.SaveFileInclude("print.nc", Libraries.print_nc);

        var vmState = host.Emulator.TryRegisterAsyncDevice(
            DeviceSpec.Create(RamSize.MB16, name: "VM"), sector: 0, out int vmId);
        if (vmState != IdState.Valid) { _out = $"register vm: {vmState.AsText}"; return; }

        using var wr = new StringWriter();
        var uartState = host.Emulator.TryRegisterDevice(
            new SynchronousIOStream(wr, PortCharEncoding.Utf16), "console", 1, out _);
        if (uartState != IdState.Valid) { _out = $"register uart: {uartState.AsText}"; return; }

        if (!host.Emulator.TryGetAsyncDeviceContext(vmId, out var vm)) { _out = "no async context"; return; }

        var res = host.Project.Compile(baseAddress: 0, optimize: false);
        if (!res.Success) { _out = string.Join("\n", res.Errors!); return; }
        if (!vm.TryLoadProgram(res.Program!, 0, out var error)) { _out = error; return; }

        ProcessorResult result = await vm.Run(new LaunchOptions(StartAddress: 0));
        _out = wr.ToString();
        if (result.Fault.Status != BiosStatus.EndProgram)
            _out += $"\nVM fault: {result.Fault.Status.AsText} at IP=0x{result.Fault.InstructionPointer:X}";
    }
}
```

Add a link to the page in `Pages/Home.razor` (`<a href="/my-demo">My demo</a>`).

For a continuous async run, see `Home.razor`: `TryRegisterAsyncDevice` + `TryGetAsyncDeviceContext` + `await vm.Run(launchOptions)` + the `LiveTextWriter`/`PumpUiAsync` pump. For manual step mode, see `Snake.razor`: `RegisterAsyncDevice` + `GetAsyncDeviceContext` + `RunStepMode` + `await _ctx.BatchStep(...)`.

**Add your own port to the monitor:**

1. In `Pages/MonochromeMonitor.cs` - a new `REG_*` and a branch in `ReadPort`/`WritePort`.
2. In `Pages/LibCode.cs` - a wrapper in `monitor_nanasm` (account for `sector 1 -> base 0x10`).
3. In `Pages/Snake.razor` - nothing, if the port is read/written only from the VM.

## How close the module is to the user

**High** for "I want to show Nantuc in the browser": two ready-made pages, a multi-file C/Nanasm editor with syntax highlighting, launch options, disassembly, separate compiler/VM outputs, live UART and registers, a live game with keyboard/D-pad input and a JS canvas, and the safe `Try*` API in `Home.razor`.

**Medium** for "I want to write my own games on Nantuc": `Snake.razor` is a dense example, but with noticeable specifics - step mode, cooperative yield, `AsyncDeviceContext`, double frame buffering. The author of their own game will have to figure out why `RunStepMode`/`await BatchStep` and not `Run()`.

**Low** for "I want to study the VM internals": this sample is about integration, not architecture (for that - `Nantuc.VmApplication`, `Nantuc.Compiler`, `Nantuc.Kernel`).

**What you should do:**
- Run `dotnet run` and open both pages - they show two different scenarios.
- To slow the snake for debugging - increase `FixedDtMs` (e.g. from 150 to 300 ms). `FrameBudgetMs` controls the pause between game-loop iterations, not the snake tick itself.
- Use `TryRegisterAsyncDevice`/`TryGetAsyncDeviceContext` for async CPU and `TryRegisterDevice` for port devices in new code - as in `Home.razor`. For the older `RegisterAsyncDevice`/`GetAsyncDeviceContext` calls used by `Snake.razor`, at least check the returned id/context result.
- For continuous async execution use `await vm.Run(launchOptions)` and read `result.Fault`, `result.Steps`, `result.Elapsed`; for `BatchStep` use `RunStepMode`.
- Pass a callback to `MonochromeMonitor` that **copies** `fb`, not one that stores a reference.

**What you should not do:**
- Expect `BatchStep` to return control "when needed" by itself - you must check `ConsumeYielded()`.
- Change `StepChunk`/`MaxStepsPerTick` without understanding that `BatchStep`, although async, executes a chunk of instructions in a batch: too large a `StepChunk` will freeze the UI, too small - will increase overhead.
- Rely on `_commander.SetInput` delivering all key presses between ticks - see [What to fix, item 6](#what-to-fix).
- Use `RegisterDevice` without checking the result - as in `Snake.razor.StartAsync` for monitor/commander; prefer `Try*` (see [What to fix, item 2](#what-to-fix)).
- Expect the disabled Debug button to invoke `DebugRun` or step debugging - it is only a placeholder.

## Special information

### `RunStepMode` + `await BatchStep` + cooperative yield

In the browser there is no `Thread.Sleep`, no `Console.ReadKey`, and no "background VM thread". That is why the game is built differently than in `Nantuc.Samples.Scratch`:

- `_ctx.RunStepMode(0)` - the VM **does not execute** until `BatchStep` is called.
- `await _ctx.BatchStep(StepChunk)` - execute up to `StepChunk` instructions.
- `_commander.SignalTick()` - the VM is "woken up": `CmdWaitTick()` will see `R_TICK_READY = 1`.
- `_commander.ConsumeYielded()` - the VM finished the tick: `CmdYield()` wrote `W_YIELD = 1`.

Order in `GameLoopAsync`:
1. `SignalTick()` -> `R_TICK_READY = 1`.
2. Loop `await BatchStep(1000)` until the VM does `CmdYield` or `MaxStepsPerTick` is reached.
3. `_score = _commander.Score` - after `ConsumeYielded`.
4. If the VM died and called `CmdGameOver` - a 900 ms overlay.
5. The frame (`_hasNewFrame`) is handed to JS.

**Important:** between ticks the VM **does not execute**. This is the CPU saving in the browser. `MaxStepsPerTick = 200_000` is a safeguard: if the VM gets stuck in `while(1)` without `CmdYield`, the loop exits by the limit and the UI does not freeze.

### `AsyncDeviceContext` for the CPU in both pages

`Home.razor` uses the safe continuous variant:

- `TryRegisterAsyncDevice(DeviceSpec.Create(RamSize.MB16, name: "ConsoleVM"), sector: 0, out int vmId)`;
- `TryGetAsyncDeviceContext(vmId, out var vm)`;
- `vm.TryLoadProgram(..., loadAddress: startAddress, out var error)`;
- `ProcessorResult result = await vm.Run(launchOptions)`.

`Snake.razor` uses the manual step variant:

- `RegisterAsyncDevice(DeviceSpec.Create(RamSize.MB16, ...), sector: 0)`;
- `GetAsyncDeviceContext(cpuId)`;
- `_ctx.RunStepMode(startAddress: 0)`;
- `await _ctx.BatchStep(StepChunk)`;
- `await _ctx.EndStepMode()`.

At the same time, the port devices are synchronous: `Home.razor` registers `SynchronousIOStream` via `TryRegisterDevice`; `MonochromeMonitor` and `SnakeCommander` inherit from `PortControlBase` and are registered via `RegisterDevice`. Both pages are mixed scenarios: async CPU + sync port devices.

### Double frame buffering

`MonochromeMonitor.WritePort(REG_COMMAND, CMD_FLUSH)` synchronously calls `_renderer(_fb, Width, Height)`. If `Snake.razor` passed `_fb` directly to `snake.js`, JS would have time to read the buffer while the VM writes the next frame. Therefore:

- `OnFrameProduced` does `Buffer.BlockCopy(fb, 0, _frameBuffer, 0, fb.Length)` and sets `_hasNewFrame = true`;
- `GameLoopAsync` copies `_frameBuffer` to base64 and passes it to JS;
- JS works with a **copy** already.

This makes `MonochromeMonitor` safe with a **synchronous** renderer. If tomorrow `renderer` becomes asynchronous, the contract will have to be changed (see [What to fix, item 10](#what-to-fix)).

### Ports are hard-wired to `B16`

`monitor_nanasm` uses `0x10..0x13`, `commander_nanasm` - `0x20..0x23`. This works as long as `DevicePortSize.B16` (`PortsOnDevice = 0x10`):

- `sector 1` (monitor) -> base `0x10`;
- `sector 2` (commander) -> base `0x20`.

If `portsPerDevice` is changed in `VmHostFactory.CreateDefault(...)` (e.g. to `B32`), the base of `sector 1` becomes `0x20`, and `monitor_nanasm` will start writing to **sector 2** (commander) instead of the monitor. This is a fragile spot inherited from Scratch.

### `commander_nanasm`: `R_INPUT` and `W_YIELD` - one offset

In `SnakeCommander`:

- `ReadPort(0x00)` -> `ConsumeInput()` (reads `_pendingInput`, resets to 0);
- `WritePort(0x00, v)` -> if `v != 0`, `_yielded = true`.

This allows `input_nanasm`/`commander_nanasm` to use **one** address `0x20` for both reading and writing. `OUT r0, r1` with `r1 = 0x20` is never confused with `IN r0, r1` with the same `r1` - they are different bus operations.

### `SetInput` and "last press wins"

`_input` is a `ConcurrentQueue<byte>`, but `SnakeCommander.SetInput` overwrites `_pendingInput`. `GameLoopAsync` drains the queue into `SetInput` on each iteration, while `CmdReadInput` consumes the value only on a game tick (`FixedDtMs`, 150 ms). If two presses are dequeued before that read, the second overwrites the first. For the snake this is fine (we want the "last direction"), but for more complex games it means input loss. See [What to fix, item 6](#what-to-fix).

### Game Over: reset **before** showing the overlay

In `snake_nc`:

```
if (tick()) {
    render();          // crash frame (head already at the collision point)
    CmdGameOver();     // _gameOver = true
    CmdYield();        // _yielded = true - Blazor will see it
    resetGame();       // _score = 0, the snake is at (16,8) again
}
```

`resetGame` is called **after** `CmdYield`. This means that by the time `ConsumeYielded` and `_score = _commander.Score` run (in `GameLoopAsync`), the VM **has already** been reset: the score is already 0. And `_showGameOver = true` shows the overlay for 900 ms. During this time `GameLoopAsync` will manage ~6 more ticks (900/150) - and the new game is already running. The player sees: "GAME OVER" for 900 ms, score 0, then the overlay disappears - and the snake has already moved 6 cells. Not a bug, but a UX quirk. See [What to fix, item 4](#what-to-fix).

### `Home.razor`: `RegexOptions.Compiled` in WAsm - a no-op

Both `NantucCRegex` and `NanasmRegex` are declared with `RegexOptions.Compiled`. In WAsm (AOT) `Reflection.Emit` is unavailable, so `Compiled` is ignored (the interpreter is used). For this editor this is acceptable, but there is no compiled-regex optimization. If desired - `RegexOptions.NonBacktracking` or source-generated `[GeneratedRegex]`.

### `Home.razor`: `async` Run and live UART pump

`RunAsync` now awaits `vm.Run(launchOptions)` on the `AsyncDeviceContext`, so it is no longer a synchronous `vm.Run()` call returning `ProcessorFault`. This is cooperative, not multithreaded: `AsyncDeviceContext.Step` yields with `Task.Yield()` periodically (the `AsyncDevice` counter uses the `0xFFFF` mask), which gives Blazor a chance to process the 80 ms pump and repaint. `PumpUiAsync` uses `Task.Delay(80, ct)` plus `InvokeAsync` to copy `LiveTextWriter.Snapshot()` into `VmOutput`; compilation and setup still run on the UI thread. If a program finishes before the first pump tick, the final `live.Snapshot()` in `finally` still supplies the complete UART text. This is the counterpart to the snake: continuous async `Run` instead of manual `BatchStep`.

### `@onkeydown:preventDefault="true"` on `<div tabindex="0">`

Suppresses **all** default keyboard actions, including `Tab` (navigation), `F5` (refresh), `Ctrl+R`, etc. See [What to fix, item 7](#what-to-fix).

### `_focusHost.FocusAsync()` and focus loss

`StartAsync` calls `FocusAsync()` on the wrapper. If the user clicks outside the game, the arrows stop working. There is no `@onfocusin`/`@onclick` handler to restore focus. See [What to fix, item 8](#what-to-fix).

## What to fix

In descending order of severity.

1. **`Snake.razor.StartAsync` / `DisposeAsync` leak `_host` on early errors or exceptions.**
   File: `Pages/Snake.razor`. After `_host = VmHostFactory.CreateDefault()`, early returns for a missing context, compile errors and load errors leave `_host` alive; `catch (Exception ex)` only sets `_running = false` and `_status`. A second Start overwrites `_host` without disposing the previous one. `DisposeAsync` sets `_disposed = true`, then calls `StopAsync()`, whose `if (!_running) return;` skips host disposal in this state.
   Fix: central cleanup in `catch`/`finally` (dispose the host and null the fields), and make component disposal release the host even when `_running` is false.

2. **`Snake.razor` - CPU and port devices are registered without checking the result.**
   File: `Pages/Snake.razor`:
   ```csharp
   int cpuId = _host.Emulator.RegisterAsyncDevice(handle, sector: 0);
   _host.Emulator.RegisterDevice(_monitor, name: "monitor", sector: 1);
   _host.Emulator.RegisterDevice(_commander, name: "commander", sector: 2);
   _ctx = _host.Emulator.GetAsyncDeviceContext(cpuId);
   if (_ctx is null) { ... return; }
   ```
   `GetAsyncDeviceContext` is checked for `null`, but the `RegisterAsyncDevice` result (`cpuId`) and both `RegisterDevice` results are not checked. If a sector is occupied, the error is lost or appears later as an unclear failure. This differs from `Home.razor`, which uses `TryRegisterAsyncDevice` / `TryGetAsyncDeviceContext` / `TryRegisterDevice` and `IdState.Valid`.
   Fix: use `TryRegisterAsyncDevice`, `TryGetAsyncDeviceContext` and `TryRegisterDevice`, check their `IdState`/boolean results and report the failure.

3. **`SnakeCommander.Score` is `int`, while `W_SCORE` is `byte`.**
   File: `Pages/SnakeCommander.cs`, `public int Score => _score;` and `case W_SCORE: _score = value; break;`. `value` is `byte`, so the displayed score is limited to `0..255`. A 32×16 field has 512 cells, so the snake could theoretically reach 509.
   Fix: use two ports (`W_SCORE_LO`/`W_SCORE_HI`) with `lo | (hi << 8)`, or document/clamp the one-byte range.

4. **`Snake.razor.GameLoopAsync` - Game Over: the new game is already running under the overlay.**
   File: `Pages/Snake.razor`, the block `if (_commander.ConsumeGameOver()) { _showGameOver = true; try { await Task.Delay(900, ct); } catch { break; } _showGameOver = false; }`.
   `resetGame()` in `snake_nc` executes immediately after `CmdYield()`, and the VM keeps ticking in the next iterations of `GameLoopAsync`. During the 900 ms overlay the VM manages ~6 ticks.
   Fix: during `_showGameOver`, **do not** call `_commander.SignalTick()` - then the VM stays in `CmdWaitTick` until the overlay ends. Or move `resetGame()` in `main` after the next `CmdWaitTick`.

5. **`Snake.razor.GameLoopAsync` - on cancellation during Game Over, `_showGameOver` is not reset.**
   File: `Pages/Snake.razor`, `try { await Task.Delay(900, ct); } catch { break; }`. If `ct` is cancelled during Game Over, the loop exits via `break` before `_showGameOver = false`. `StopAsync` does not reset the overlay, so it can stay visible until the next `StartAsync`/render.
   Fix: `try { await Task.Delay(900, ct); } finally { _showGameOver = false; }` or reset `_showGameOver` in `StopAsync`.

6. **`SnakeCommander.SetInput` loses intermediate presses between ticks.**
   File: `Pages/SnakeCommander.cs`, `public void SetInput(byte key) { if (key != 0) _pendingInput = key; }`.
   In 150 ms the user can press 2–3 arrows; `_input` (`ConcurrentQueue`) saves them, but `GameLoopAsync` drains the queue on every loop iteration, calling `SetInput` for each; `SetInput` overwrites `_pendingInput`. As a result, `CmdReadInput` sees only the **last** one.
   Fix: either `_pendingInputs` - a queue in `SnakeCommander` (with a limit so it doesn't grow), or in `GameLoopAsync` pass only the last press (as now, but **deliberately**), documenting "last wins". For the snake this is OK, for RTS/fighting - not.

7. **`Snake.razor` - `@onkeydown:preventDefault="true"` suppresses `Tab`/`F5`/`Ctrl+R`.**
   File: `Pages/Snake.razor`, `<div class="snake-wrap" tabindex="0" @onkeydown:preventDefault="true">`.
   Breaks accessibility and default browser hotkeys.
   Fix: remove `preventDefault` from the div and call `e.preventDefault()` only for handled keys - but a Blazor event does not allow `preventDefault` from C#; use a JS `keydown` handler with `preventDefault` only for `Arrow*`/handled keys, or leave it as is and document it.

8. **`Snake.razor` - no focus restoration after clicking outside the game.**
   File: `Pages/Snake.razor`. `_focusHost.FocusAsync()` is called only in `StartAsync`; the wrapper has `tabindex="0"` but no `@onclick`/`@onfocusin`. The D-pad buttons live inside the same wrapper, so they keep keyboard events bubbling, but a click on the page outside the wrapper still loses focus.
   Fix: add `@onclick="_ => _focusHost.FocusAsync()"` on `.snake-wrap` (or `@onfocusin`) and/or `tabindex="-1"` on the `<canvas>`.

9. **`Snake.razor` - a `snake.js` load failure is only logged to the console.**
   File: `Pages/Snake.razor`, `OnAfterRenderAsync(first)` catches `JSException` and calls `Console.Error.WriteLine("Failed to load snake.js: ...")`; `_js` remains `null`, there is no retry and no visible status. The VM loop starts anyway, but the canvas stays blank (`_hasNewFrame` is only cleared inside the render branch that also checks `_js is not null`).
   Fix: surface the failure in `_status`, retry the import, and optionally wait for `_js` in `StartAsync`.

10. **`MonochromeMonitor` - `_renderer(_fb, Width, Height)` exposes the live buffer.**
    File: `Pages/MonochromeMonitor.cs`, `CMD_FLUSH`. In `Snake.razor` `OnFrameProduced` copies, so it is currently safe. But the `Action<byte[], int, int>` contract does not guarantee this.
    Fix: XML-doc `/// <summary>Renderer must copy the buffer; it is reused on next flush.</summary>` or pass a copy (an extra 512 bytes per frame - negligible).

11. **`Snake.razor.GameLoopAsync` - a halted VM causes empty `BatchStep` iterations.**
    File: `Pages/Snake.razor`, `while (total < MaxStepsPerTick && _running) { await _ctx!.BatchStep(StepChunk); ... }`.
    `AsyncDevice.BatchStep` stops its inner loop as soon as `Processor.IsRunning` is false, but `GameLoopAsync` still increments `total` by `StepChunk` and repeats until `MaxStepsPerTick` - 200 empty calls per tick after `HALT`.
    Fix: check `_ctx.IsRunning` and break when it is false, or make `BatchStep` report how many steps were executed.

12. **`Snake.razor` - `OnFrameProduced` uses `_frameBuffer!` without a check.**
    File: `Pages/Snake.razor`, `Buffer.BlockCopy(fb, 0, _frameBuffer!, 0, fb.Length)`. Currently safe (the buffer is initialized before `RunStepMode`), but `!` is a potential NRE during refactoring.
    Fix: `if (_frameBuffer is null || _frameBuffer.Length < fb.Length) return;` - and allocate a matching buffer if needed.

13. **`Snake.razor` - `_score`/`_showGameOver`/`_status` are not `volatile`.**
    File: `Pages/Snake.razor`. In single-threaded WAsm - safe. When ported to Server/Blazor Hybrid with a background thread - a race.
    Fix (preventively): either document the "single-threaded assumption", or use `volatile` / `lock`.

14. **`Snake.razor` - no pause.**
    File: `Pages/Snake.razor`. Only Start/Stop. "Pause" is implemented as Stop+Start (recreating `VmHost` and the VM, the score is lost). For debugging - inconvenient.
    Fix: stop feeding the loop without disposing the host/context, or add a separate Pause/Resume button.

15. **`Snake.razor` - `lastFrame` is declared but not used.**
    File: `Pages/Snake.razor`, `long lastFrame = lastTick;` and `lastFrame = now;` in the render block. Dead code.
    Fix: remove it (or use it for an FPS counter).

16. **`Home.razor` - one `StartAddress` is used for compilation, loading and VM start.**
    File: `Pages/Home.razor`. `TryParseStartAddress` feeds `Compile(baseAddress: startAddress, ...)`, `TryLoadProgram(..., loadAddress: startAddress, ...)` and `new LaunchOptions(startAddress, ...)`. This is convenient for the default zero-based flow, but cannot relocate the load/start address independently (for example, load at `compilation.StartAdress` and start at another entry point).
    Fix: split the fields/launch parameters or derive load/start from `CompilationResult` metadata, and document the chosen policy.

17. **`Home.razor` - the Debug button is only a placeholder.**
    File: `Pages/Home.razor`. `<button ... disabled title="В разработке">Debug (в разработке)</button>` never calls `DebugRun` / `RunStepMode` / `StepDebug`. The current `DebugRun` exists in the API and returns `ProcessorResult`, but is not wired into the page.
    Fix: implement the debug UI or remove the button until it works.

18. **`Home.razor` - no semantic/file validation beyond the compile step.**
    File: `Pages/Home.razor`. `CreateFile` only trims the name and checks case-insensitive duplicates; the placeholder suggests `.nc|.nanasm`, but any non-empty suffix is accepted and unknown suffixes are treated as Nantuc C. The `main` flag is only a project-role choice, not proof that the program has exactly one `main()`; missing/duplicate `main()` is reported by compiler diagnostics. `.nanasm` is the only suffix giving the Nanasm highlighting profile.
    Fix: validate the extension/name, warn about unsupported suffixes, and show compiler diagnostics for missing/duplicate `main` (semantic validation is outside this regex editor).

19. **`Home.razor` - highlighting is regex-based and has false positives.**
    File: `Pages/Home.razor`. The library `NanasmDirectives` regex has unescaped dots in `.section`, `.byte`, etc., so tokens like `Xsection` can be highlighted. The Nanasm profile has no call/method group (only `NantucCRegex` has `method`), and strings/comments are matched without full parser context.
    Fix: fix the library regexes or use a tokenizer/parser; for the sample, document the limitation.

---

**Comparison with `Nantuc.Samples.Scratch`:**

| Aspect | Scratch (console) | InWeb (browser) |
|---|---|---|
| VM execution | `ctx.Run()` (blocking) | Home: `await vm.Run(launchOptions)` (continuous async); Snake: `RunStepMode` + `await BatchStep` (cooperative) |
| VM context | `DeviceContext` | `AsyncDeviceContext` |
| Waiting for a tick | `Halt()` + `WakeProcessor` | `CmdWaitTick()` (busy-poll via port) |
| Input | `portBus.WritePort(0, code)` (loopback) | `SnakeCommander` on `sector 2` |
| Rendering | ANSI in `Console` | `snake.js` + `<canvas>` (JS Interop) |
| Frame buffering | none (ANSI immediately) | Snake: double (`_fb` -> `_frameBuffer` -> JS); Home: `LiveTextWriter` snapshots into the VM panel |
| CPU registration | `RegisterDevice` + `!` (legacy) | Home: `TryRegisterAsyncDevice` + `TryGetAsyncDeviceContext`; Snake: `RegisterAsyncDevice` + `GetAsyncDeviceContext` |
| Port registration | `RegisterDevice` + `!` | Home - `Try*`; Snake - `RegisterDevice` without `Try*` |
| Timer | `System.Threading.Timer` | Snake: `Task.Delay` in the game loop; Home: 80 ms `Task.Delay` in the UART pump |
| `Halt` | present (`halt_nanasm`) | absent (`commander_nanasm`) |
| `keyboard.nanasm` | present (unused) | absent (input via `SnakeCommander`) |

Both samples are about the same game, but with **different transport layers**. Scratch is useful as "how to quickly run the VM in the console", InWeb - as "how to embed the VM in a browser UI".
