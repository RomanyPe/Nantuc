# Nantuc.VmApplication.Extensions - README

Extensions for the core API: disassembler, debugger, I/O devices, async device, standard optimizations (AST and IR), one-line compilation utilities, built-in Nantuc C/nanasm libraries.

Depends on `[Nantuc.VmApplication]` (transitively on `Diagnostics`, `Kernel`, `Contracts`, `Common`; directly from `Common` it uses `OpCode`, `AlignUp`, `InstructionDecoder`).

[← Root](../README.md), [VmApplication](../../src/Nantuc.VmApplication/README.md), [Diagnostics](../../src/Nantuc.Diagnostics/README.md), [Kernel](../../src/Nantuc.Kernel/README.md), [Common](../../src/Nantuc.Kernel.Common/README.md), [Contracts](../../src/Nantuc.Kernel.Contracts/README.md), [Diagnostics](../../src/Nantuc.Kernel.Diagnostics/README.md), [STDLIBRARIES](STDLIBRARIES.md)

## Contents
- [About this module](#about-this-module)
- [Local project structure](#local-project-structure)
- [API](#api)
- [API usage examples](#api-usage-examples)
- [User orientation of the module](#user-orientation-of-the-module)
- [What was fixed in this version](#what-was-fixed-in-this-version)
- [Special notes](#special-notes)
- [What needs to be fixed](#what-needs-to-be-fixed)

---

## About this module

`Nantuc.VmApplication.Extensions` provides "ready-made solutions" ("batteries") for the core API. There are no new core abstractions here, only extensions on top of existing ones: `DeviceContext`, `AsyncDeviceContext`, `VmHost`, `VmHostProject`, `VmEmulator`, `IPortController`. You do not have to include this module - the core API works without it. But with it you get:

- **Disassembler** (`Disassembler` / `StringDisassembler` / `InstructionFormatter` / `NanasmDecompiler`): splits `CompilationResult.Program` (or raw image bytes) into `DecodedInstruction[]` + `DecodedDataChunk[]`, formats a textual representation (like `objdump`), and decompiles the `DisassemblyResult` back into compilable Nanasm source.
- **Debugger** (`Debugger`): step-by-step execution on top of `DeviceContext` - `Step` / `StepOver` / `StepOut` / `Continue` / `ContinueTo` / `RunToEnd`, breakpoints, best-effort call stack recovery, RAM reading (`ReadUInt16/32/64`, `ReadCString`), disassembling the current instruction via `StringDisassembler`. It does not use `AsRawDevice` or `unsafe` - only the public API of `DeviceContext` / `ProcessorSnapshot`.
> the debugger is in need of an overhaul
- **I/O devices** (`NumericIOStream`, `SynchronousIOStream`, `QueuedIOStream`): output bytes/UTF-8/UTF-16 from the VM to a `TextWriter`. Plus `PortCharEncoding` and `OutputPortLayout` (8-byte window layout).
- **Async device** (`AsyncDevice`, `AsyncDeviceContext`, `AsyncDeviceExtension`, `ReusableWakeSignal`): a VM device with its own RAM, processor, and I/O port block; asynchronous `Run` / `DebugRun` / `Step` / `StepDebug`, HALT/wake support, Step/Continuous modes, helper registration methods, and memory utilities. Namespace - `Nantuc.VmApplication.Extensions.AsyncDeviceExtensions`.
- **Compilation utilities** (`ProjectExtension`, `VMHostRunExtensions`): `host.Project.CompileToIR("int main(){}", 0, true, SourceLanguage.NantucC)` and `host.RunAndKeep(...)`, `host.RunOnce(...)`, `host.RunAndCleanup(...)` - one line instead of a pipeline - plus their async counterparts `host.AsyncRunAndKeep(...)`, `host.AsyncRunOnce(...)`, `host.AsyncRunAndCleanup(...)`, built on `AsyncDeviceContext`. All variants can register UART via `QueuedIOStream` if the `output` parameter is passed.
- **Built-in libraries** (`Libraries`): string constants `heap_nanasm`, `alloc_nc`, `io_nanasm`, `print_nc`, `imath_nc`, `bitops_nc`, `ovf_nc` for `#include`. See [STDLIBRARIES.md](STDLIBRARIES.md) for details.
- **RAM utilities** (`DeviceContextExtensions`, plus the same set for `AsyncDeviceContext`): `GetRamAsNewArray` / `GetAllRamAsNewArray`, `CopyRamTo` to `Span<byte>` / `byte[]` / `Memory<byte>` / `Stream`, `ReadRam<T>` / `CopyRamTo<T>` for `unmanaged` types, `TryCopyRamTo` without exceptions - reading memory of a **stopped** VM (all except `TryCopyRamTo` throw `InvalidOperationException` if `ctx.IsRunning`).
- **Bytecode utilities** (`BytecodeExtension`): `GetOpCodeSafety` / `GetUnsafeOpCodes` - static analysis of `CompilationResult.Program` for `*_UNSAFE` opcodes (`OpCodeSafety.Safe` / `HasUnsafe` / `Unknown`) and their locations (`UnsafeOpCodeLocation(OpCode, Offset, Ip)`). Useful for checking untrusted code before running.

The key idea is not to change the `Nantuc.VmApplication` contract, but to extend it. All rules implement `IAstOptimizationRule` / `IOptimizerIRRule` from the compiler, all I/O devices inherit `PortControlBase` from `VmApplication`, the debugger works through `DeviceContext.RunStepMode` / `StepDebug` / `GetRegistersSnapshot` / `NativeReadOnlyBuffer`, and `AsyncDevice` implements `IPortController` while owning its own `MemoryBus` / `Processor`. No new interfaces in `Contracts`.

---

## Local project structure

Namespaces match folders:
```text
Nantuc.VmApplication.Extensions/
 ├── Nantuc.VmApplication.Extensions.csproj   # net10.0, ref -> VmApplication
 ├── AsyncDevice/
 │   ├── AsyncDevice.cs                        # AsyncDevice : IPortController - own RAM + Processor + port block, async Run/DebugRun/Step
 │   ├── AsyncDeviceContext.cs                 # AsyncDeviceContext - Step/Continuous/None modes, run/step/RAM/ports
 │   ├── AsyncDeviceExtension.cs               # extensions for VmEmulator/ManagerDevices/AsyncDeviceContext + RAM utilities
 │   └── ReusableWakeSignal.cs                 # wake signal IValueTaskSource<bool> for HALT/sleep (internal support)
 ├── Bytecode/
 │   └── BytecodeExtension.cs                  # extension for CompilationResult: GetOpCodeSafety / GetUnsafeOpCodes + OpCodeSafety + UnsafeOpCodeLocation + IsUnsafeOpcode
 ├── Diagnostics/
 │   └── DiagnosticsCompilerExtension.cs       # extension for IReadOnlyDictionary<ErrorCode,string> (ValidateAllCodesCovered / TryValidateAllCodesCovered) - see "What needs to be fixed", item 3
 ├── Debugging/
 │   ├── Debugger.cs                           # step debugger based on DeviceContext: Step/StepOver/StepOut/Continue/ContinueTo/RunToEnd/breakpoints/RAM/disassembler/stack
 │   ├── DebugStop.cs                          # readonly record struct: Reason + IP + StepCount + ProcessorSnapshot + ProcessorFault
 │   ├── DebugStopReason.cs                    # enum: None/StepComplete/Breakpoint/Completed/Faulted/Sleeping/StepLimit/UserStop/Error
 │   └── CallStackFrame.cs                     # readonly record struct: Index + ReturnAddress + StackAddress (best-effort recovery)
 ├── DeviceCtx/
 │   └── DeviceContextExtensions.cs            # GetRamAsNewArray, CopyRamTo
 ├── Disassembler/
 │   ├── DecodedDataChunk.cs                   # record struct (Address, Value, Bytes, DecodedString, ByteLength)
 │   ├── DecodedInstruction.cs                 # record struct (Address, RawInstruction, OpCode, Reg1, Reg2, DataSize, Data64?, ByteLength)
 │   ├── Disassembler.cs                       # public static: extension(res).Disassemble(int?) and Disassemble(ReadOnlySpan<byte>, int?, ulong) -> DisassemblyResult
 │   ├── DisassemblyResult.cs                  # sealed: Instructions, DataChunks, BaseAddress, CodeSize, TotalSize, BytesConsumed, HasDataSection; ToNanasm()
 │   ├── InstructionFormatter.cs               # static: Format(DisassemblyResult | DecodedInstruction); Format(StringBuilder, ...)
 │   ├── NanasmDecompiler.cs                   # static: Decompile(DisassemblyResult) -> compilable Nanasm; extension(res).DecompileToNanasm(int?)
 │   └── StringDisassembler.cs                 # static: Disassemble(ReadOnlySpan<byte>, int, ulong) -> string; extension(res).DisassembleToString()
 ├── Emulator/IO/
 │   ├── NumericIOStream.cs                    # synchronous: writes numeric character codes
 │   ├── OutputPortLayout.cs                   # const: WindowSize=8, Data=0, Status=1, Flush=2
 │   ├── PortCharEncoding.cs                   # enum: BytePerChar | Utf8 | Utf16
 │   ├── QueuedIOStream.cs                     # asynchronous: Channel<byte> + background drain
 │   └── SynchronousIOStream.cs                # synchronous: writes characters
 ├── Host/
 │   ├── HostExtensions.cs                     # RunOutcome + AsyncRunOutcome + RunAndKeep / RunAndCleanup / RunOnce + AsyncRunAndKeep / AsyncRunAndCleanup / AsyncRunOnce (+ UART via QueuedIOStream if output != null)
 │   └── ProjectExtension.cs                   # Compile/CompileToIR from string/strings + SaveFileInclude/SaveFileProject
 ├── StdLibraries/
 │   └── Libraries.cs                          # static class Libraries: heap_nanasm, alloc_nc, io_nanasm, print_nc, imath_nc, bitops_nc, ovf_nc
 └── Optimizations/
     ├── OptimizationIdExtension.cs            # WithIRPrefix / WithRule / WithASTNodePrefix
     └── IRLog.cs                              # IRLog : IRogOptimization - optimization log formatting
```

**Organizational notes:**
- The folder and namespace are `StdLibraries`, the file and public class are `Libraries`. Historically the folder was called `Librares`, and older docs used `Librare` - both typos have been fixed. Namespace `Nantuc.VmApplication.Extensions.StdLibraries`, class `Libraries`.
- `OptimizationIdExtension.cs` contains only extension methods for `OptimizationId`.
- `IRLog.cs` is a separate file for logging IR rules (namespace `Nantuc.VmApplication.Extensions.Optimizations`).
- `Diagnostics/DiagnosticsCompilerExtension.cs` - extension for `IReadOnlyDictionary<ErrorCode, string>` (`ValidateAllCodesCovered`/`TryValidateAllCodesCovered`). According to changelog 0.7.2 these methods are marked as removed; the file is still present in the code - see [What needs to be fixed](#what-needs-to-be-fixed), item 3.
- `Debugging/` - a new layer on top of `DeviceContext`, it does not change `Nantuc.VmApplication`. The debugger is not thread-safe (except `RequestStop`), which matches the `DeviceContext` model. The call stack is recovered heuristically - the VM does not store a frame pointer. See [Special notes](#special-notes) for details.
- `AsyncDevice/` - namespace `Nantuc.VmApplication.Extensions.AsyncDeviceExtensions`. `AsyncDevice` implements `IPortController`, owns `MemoryBus` and `Processor`, and is registered as a regular device. `AsyncDeviceContext` mirrors the run/step model of `DeviceContext` with explicit `Step` / `Continuous` / `None` modes. `AsyncDeviceExtension` adds helper registration methods and RAM utilities. `ReusableWakeSignal` is public only as internal support for HALT/sleep waiting - it is not the main API.
- `Bytecode/` - static analysis of `CompilationResult.Program`, does not affect `DeviceContext` / `VmEmulator`.
- `Host/HostExtensions.cs` - synchronous `RunAndKeep` / `RunOnce` / `RunAndCleanup` accept `deviceName` / `sector` / `output` / `encoding` and use only the safe API (`TryRegisterDevice`, `TryGetDeviceContext`, `TryLoadProgram`), without `!` - except for one unconditional `UnregisterDevice(uartId!.Value)` at the end of `RunAndKeep`, which is a bug when `output == null` (see [What needs to be fixed](#what-needs-to-be-fixed), item 19). Async `AsyncRunAndKeep` / `AsyncRunOnce` / `AsyncRunAndCleanup` mirror the synchronous API on top of `AsyncDeviceContext`, but currently do not unregister UART at all (see item 20).

---

## API

### Disassembler
- `compilation.Disassemble()` - the whole stream as code; `compilation.Disassemble(codeSize: compilation.CodeSize)` - with a data section.
- `Disassembler.Disassemble(ReadOnlySpan<byte> program, int? codeSize = null, ulong baseAddress = 0)` - the same for raw image bytes.
- Format: `XXXXXXXX: XXXXXXXX MNEMONIC [data = 0x...]` - like in `objdump`. For the data section: `XXXXXXXX: XX XX ... .data 0xXXXXXXXXXXXXXXXX "string"`.
- `NanasmDecompiler.Decompile(DisassemblyResult)`, `disassembly.ToNanasm()` and `compilation.DecompileToNanasm(codeSize)` return compilable Nanasm source. Control-flow targets and absolute data/memory addresses become labels `label_1`, `label_2`, ... in ascending address order; the `.data` section is emitted as raw `.byte` directives (8 bytes each, the last one may be shorter) without splitting by type. Byte-identical reassembly requires the `.data` section to start on an 8-byte boundary (pass the code size including alignment padding, e.g. `compilation.CodeSize`); otherwise `NotSupportedException` is thrown.

### Debugger
- `DebugStopReason` - `enum`: `None` (debugger has not stopped yet), `StepComplete` (one instruction executed), `Breakpoint` (breakpoint hit), `Completed` (program executed END), `Faulted` (BiosStatus != EndProgram && != Success), `Sleeping` (HALT), `StepLimit` (step limit reached in Continue), `UserStop` (RequestStop()), `Error` (internal debugger error).
- `DebugStop` - `readonly record struct`: contains `Reason`, `InstructionPointer`, `StepCount`, `Snapshot`, `Fault`. The `IsTerminal` property returns `true` if the reason is `Completed`, `Faulted`, or `Error`.
- `CallStackFrame` - `readonly record struct`: `Index`, `ReturnAddress`, `StackAddress`.
- `Debugger` - `sealed class : IDisposable`.
  - **Behavior**:
    - `Load` - calls `ctx.LoadProgram` + `ctx.RunStepMode(startAddress)`; after the call `IsActive == true`, but no instruction has been executed yet. `Debugger` is one-shot for one `Load` - a repeated call throws `InvalidOperationException` (protection against leaking step mode; a new `Debugger` is needed for a new run).
    - `Step` - one instruction via `ctx.StepDebug(onStep)`; result is a `DebugStop` with the processor snapshot from the callback.
    - `StepOver` - if the current instruction is `CALL` / `CALL_IND`, execution continues to the return address (`ip + 4` for `CALL_IND`, `AlignUp(ip + 4, 8) + 8` for `CALL`); otherwise behaves like `Step`.
    - `StepOut` - executes `Step` until `rSP` becomes greater than the value at call time. Best-effort: if the function uses `PUSH`/`POP` for temporary values, the semantics break (see [What needs to be fixed](#what-needs-to-be-fixed), item 11).
    - `Continue` - executes `StepDebug` until `Breakpoint` / `Completed` / `Faulted` / `Sleeping` / `StepLimit` / `UserStop`. At the beginning it checks `_skipBreakpointOnce` so that `Continue` -> breakpoint -> `Continue` does not loop.
    - `ContinueTo(addr)` - temporarily adds a breakpoint at `addr`, calls `Continue`, removes the breakpoint. If a user breakpoint already existed at `addr`, it is preserved.
    - `RunToEnd` - `Continue` with a temporarily cleared breakpoint set (to "reach the end while ignoring breakpoints").
    - `RequestStop` - the only method safe to call from another thread: `volatile bool _stopRequested`. The `Continue`/`StepOver`/`StepOut` loops check it on each iteration.
    - `Wake` - `ctx.Resume()`; enqueues `OpCode.WAKE`. Needed if the debugger stopped on `HALT` and you want to continue without `Stop`/re-`Load`.
    - `ReadRam` / `CopyRamTo` - via `ctx.NativeReadOnlyBuffer`; throw `ArgumentOutOfRangeException` when out of bounds and `ObjectDisposedException` after `Dispose`. Unlike `DeviceContextExtensions.GetRamAsNewArray`, they **do not** throw `InvalidOperationException` when `IsRunning` - the debugger usually reads memory exactly while stopped.
    - `ReadUInt16/32/64` - little-endian via `BinaryPrimitives` (matches the `MemoryBus` contract).
    - `ReadCString` - reads bytes until `0`; `maxLength` (default 1024) protects against reading all RAM if the string is not terminated.
    - `CurrentInstruction` / `DisassembleAt` / `DisassembleProgram` - use `StringDisassembler.Disassemble`; format as in `objdump`. `DisassembleProgram` disassembles the range `[startAddress, loadAddress + program.Length)` fixed in `Load`.
    - `GetCallStack` - best-effort: scans the stack (`[rSP, RamSize)`) for 8-byte values in the range `[ProgramStart, ProgramEnd)` aligned to 4. False positives are possible (values of local variables). `maxDepth` limits depth (default 16).
    - `Stopped` - event fired after every `DebugStop` (including the final one). Convenient for logging/visualization.

### Async device
Namespace: `Nantuc.VmApplication.Extensions.AsyncDeviceExtensions`.
- `AsyncDevice` - `sealed class : IPortController`:
  - **Behavior**:
    - Own RAM/CPU/ports - `AsyncDevice` creates its own `MemoryBus` (`RamSize`) and `Processor` on a shared `PortBus`; `MaxRamSize` - RAM length, `NativeReadOnlyBuffer` - read-only view of RAM. Implements `IPortController`, so it is registered as a regular device.
    - Not thread-safe - `Run`, `DebugRun`, `Step`, `BatchStep`, `StepDebug`, `BatchStepDebug`, `LoadProgram`, and `RunStep` must not be called concurrently. `Stop`, `WakeProcessor`, and `EnqueueExternalCommand` are safe cross-thread methods.
    - `LoadProgram` - aligns `loadAddress` to 8, checks `loadAddress + program.Length <= RAM`, loads via `MemoryBus.LoadProgram`, then initializes the heap pointer via `InitRegHP(AlignUp(loadAddress + length, 8))`. Throws `InvalidOperationException` if the program does not fit. `TryLoadProgram` returns `false` in that case (and if the device has been destroyed).
    - `Run` - blocking async loop via `await Step()`. With `limit`, each iteration checks `StepCount >= limit` and enqueues `BiosStatus.InfinityLoop`; cancellation enqueues `BiosStatus.HostStopped` and performs one additional `Step()` so the processor can observe the stop status. Returns `ProcessorFault` from `GetDiagnosticData()`.
    - `DebugRun` - the same loop with optional `delay` (ms) between steps and an `onStep` callback. The current implementation calls `onStep` before each `Step()` (snapshot before the step), and also before checking the step limit.
    - `Step` - performs one processor step. If the processor is sleeping (`HALT`), waits for `ReusableWakeSignal.WaitAsync(_processorPolicy.SleepWaitTimeout)`; otherwise, if still running, increments `StepCount`. Every `0xFFFF` steps it yields via `Task.Yield()`.
    - `RunStep` - resets the processor and launches it at `start ?? 0` (aligned to 8) without starting the loop; useful for manual `Step`/`StepDebug`. The XML comment mentions "end of RAM" for `null`, but the current code uses `0`.
    - `Stop` - enqueues `BiosStatus.HostStopped`, sets the wake signal, and cancels the current `Run`/`DebugRun` CTS if present. Safe from another thread.
    - Ports - `ReadPort` returns `0` for an invalid offset; `WritePort` ignores an invalid offset.
    - `WakeProcessor` / `EnqueueExternalCommand` - enqueue an external command (`WAKE` or an arbitrary raw instruction) and set the wake signal.
    - `Dispose` - idempotent: `Stop()`, dispose RAM and wake signal.
- `AsyncDeviceContext` - `public class`:
  - **Behavior**:
    - Modes - `AsyncDeviceContext` manages a single device with an internal `Step` / `Continuous` / `None` mode. `Run` / `DebugRun` set `Continuous` and reset to `None` in `finally`; `RunStepMode` sets `Step`; `Stop` / `EndStepMode` reset to `None`. A conflicting mode throws `InvalidOperationException`.
    - `Run` / `DebugRun` - use `LaunchOptions.Default` / `LaunchOptionsDebug.Default` if `opt == null`; throw if the device is already running or another mode is set.
    - `RunStepMode` - initializes the device for manual step-by-step execution via `RunStep`; does not execute an instruction.
    - `StepDebug` / `BatchStepDebug` - require `Step` mode; delegate to `AsyncDevice.StepDebug` / `BatchStepDebug`. As in `AsyncDevice`, the callback is currently called before the step.
    - `Stop` - calls `_device.Stop()`; if the context is in `Step` mode, additionally calls `await _device.StepDebug(null)` so the processor can observe the stop status, then resets the mode to `None`.
    - `LoadProgram` / `ResetMemoryRam` - throw `InvalidOperationException` if the device is running. `TryLoadProgram` returns `false` with an `error` string if the device is running or out of bounds.
    - `Pause` / `Resume` - enqueue `OpCode.HALT` / `OpCode.WAKE` via `EnqueueExternalCommand`.
    - Not thread-safe - the context mode is not protected by a lock; use it from a single coordinating thread, as with `DeviceContext`.
- `AsyncDeviceExtension` - `public static class`:
  - **Behavior**:
    - `RegisterAsyncDevice` - creates `AsyncDevice` from `spec.RamSize` / `spec.ProcessorFaultPolicy` and registers it via `VmEmulator.RegisterDevice` (throwing variant). `TryRegisterAsyncDevice` returns `IdState` and `id`.
    - `TryGetAsyncDeviceContext` / `GetAsyncDeviceContext` - wrap an existing `AsyncDevice` registered in the emulator into a new `AsyncDeviceContext`.
    - RAM utilities - mirror `DeviceContextExtensions`: all methods except `TryCopyRamTo` throw `InvalidOperationException` when `ctx.IsRunning`; `TryCopyRamTo` returns `false` in that case. Bounds are checked with `ArgumentOutOfRangeException`; copying is byte-by-byte via `NativeReadOnlyBuffer`; typed reads use `MemoryMarshal` and do not require `unsafe`.
- `ReusableWakeSignal` - `public sealed class : IValueTaskSource<bool>, IDisposable`:
  - **Behavior**:
    - `Set()` when nobody is waiting captures the signal; the next `WaitAsync` immediately returns `true` and consumes the capture.
    - `WaitAsync(timeout)` returns `false` on timeout.
    - Re-entering `WaitAsync` is not supported: if a wait is already in progress, another `WaitAsync` immediately returns `true`.
    - Continuations run asynchronously (`RunContinuationsAsynchronously = true`).
    - Used by `AsyncDevice.Step()` when the processor enters `HALT`/sleep.

### I/O devices
- `PortCharEncoding`: `enum { BytePerChar, Utf8, Utf16 }`.
- `OutputPortLayout` - 8-byte window layout: `WindowSize = 8`, `Data = 0` (write: byte to output; read: 0), `Status = 1` (0 - ready, 1 - unprocessed data present), `Flush = 2` (write 1 - flush buffer).
- `SynchronousIOStream : PortControlBase`: `WritePort(Data, value)` -> `_writer.Write(...)` + `Flush()`. `WritePort(Flush, _)` -> `_writer.Flush()`. `ReadPort(_)` -> 0. `WakeProcessor()` -> `_writer.Flush()`.
- `NumericIOStream : PortControlBase` - synchronous, writes numeric character codes. Format: `"42 "` or `"0x2A "`.
- `QueuedIOStream : PortControlBase` - asynchronous via `Channel<byte>`. `WritePort(Data, value)` -> `Channel.Writer.TryWrite(value)` + `Interlocked.Increment`. `ReadPort(Status)` -> `1` if pending data exists, otherwise `0`. `WritePort(Flush, _)` - polls for up to 2 seconds. `Dispose` -> `Complete` + `_drainTask.Wait(5s)`.

### Optimizations
- `AstOptimizerExtension`: does not add standard AST rules due to code generator changes
- `OptimizationIdExtension`: does not add standard IR rules due to code generator changes
- `IRLog`: class for formatting optimization logs.

**`OptimizationIdExtension`**:

```csharp
public static class OptimizationIdExtension 
{
    extension(OptimizationId id)
    {
        public OptimizationId WithIRPrefix();          // prefix "IR."
        public OptimizationId WithRule();              // suffix "-rule"
        public OptimizationId WithASTNodePrefix();     // prefix "astnode-opt."
    }
}
```

**`IRLog`**:

```csharp
public class IRLog(OptimizationId id) : IRogOptimization
{
    public OptimizationId Id => id;                  // no additional prefix
    public void Append(int passCount, AsmItem item); // formats AsmItem into a string
    public void Append(int pass, string message);
    public void Clear();
    public IReadOnlyList<OptimizationLogEntry> GetLogs(); // returns the log, does NOT clear it
}
```

### Compilation and run utilities
- `ProjectExtension`: methods `CompileToIR`, `Compile`, `SaveFileInclude`, `SaveFileProject`. `localPath` is not checked for `..` - see [What needs to be fixed](#what-needs-to-be-fixed).
- `VMHostRunExtensions`: provides `RunOutcome` and `AsyncRunOutcome` records, plus extension methods for `VmHost`:
  - Synchronous: `RunAndKeep`, `RunAndCleanup`, `RunOnce`.
  - Asynchronous: `AsyncRunAndKeep`, `AsyncRunAndCleanup`, `AsyncRunOnce`.
  - **Synchronous behavior**: `RunAndKeep` compiles, registers the VM, loads, and runs. If `output != null` is passed, it additionally registers `QueuedIOStream` as a device. **Important current bug**: at the end of `RunAndKeep` it unconditionally calls `host.Emulator.UnregisterDevice(uartId!.Value)` - when `output == null`, `uartId` is `null`, and this throws `InvalidOperationException`. See [What needs to be fixed](#what-needs-to-be-fixed), item 19.
  - **Asynchronous behavior**: `AsyncRunAndKeep` creates the VM via `TryRegisterAsyncDevice` and runs it via `await ctx.Run(...)`. **Mismatch**: unlike synchronous `RunAndKeep`, it does **not** unregister UART before returning - UART remains registered on success and on early returns after UART registration. See item 20.

### Built-in libraries
- `Libraries` - `static class` with string constants (namespace `Nantuc.VmApplication.Extensions.StdLibraries`):
  - `heap_nanasm` - heap functions.
  - `alloc_nc` - first-fit allocator with splitting and coalescing.
  - `io_nanasm` - `func_In`, `func_Out`.
  - `print_nc` - printing functions via `io_nanasm`.
  - `imath_nc` - math functions (`imin`, `imax`, `igcd`, `ipow`, `uisqrt`, etc.).
  - `bitops_nc` - bit operations (`upopcount`, `uclz`, `rotl64`, `unext_pow2`, etc.).
  - `ovf_nc` - overflow checks for 32-bit signed and 64-bit unsigned operations.
  - **Important**: the bug in `FunctionGenerator.GenerateFunction` (asymmetric push/pop of saved registers, which broke `alloc_nc` with 3–4 local variables) has been fixed. Therefore the workaround "store state in global variables" is no longer needed: in the next iteration `alloc_nc` can (and should) be rewritten using local variables. The current code still stores state in global variables as legacy.

### RAM utilities
- `DeviceContextExtensions` - extension for `DeviceContext`. All methods read RAM via `NativeReadOnlyBuffer`; none uses `unsafe`/`AsRawDevice`.
  - All methods except `TryCopyRamTo` throw `InvalidOperationException` if `ctx.IsRunning`. `TryCopyRamTo` returns `false` in that case.
  - Bounds are checked via `ArgumentOutOfRangeException`.
  - `CopyRamTo(Stream, ...)` reads RAM in chunks of `bufferSize` and writes to the stream.
  - `ReadRam<T>` / `CopyRamTo<T>` use `MemoryMarshal` and do not require `<AllowUnsafeBlocks>`.
  - The same set of RAM utilities is available for `AsyncDeviceContext` via `AsyncDeviceExtension`.

### Bytecode utilities
- `BytecodeExtension` - static analysis of `CompilationResult.Program`, does not affect `DeviceContext`/`VmEmulator`.
  - `GetOpCodeSafety()`: returns `Unknown` (if the program is not compiled or is truncated), `HasUnsafe` (if at least one `*_UNSAFE` opcode is found), or `Safe` (if the program was scanned up to `actualCodeSize` and no unsafe opcodes were found).
  - `GetUnsafeOpCodes()` - returns a list of all `*_UNSAFE` opcodes with their `OpCode`, `Offset` (in the `Program` byte array), and `Ip` (virtual address).
  - `IsUnsafeOpcode` - `true` for `LOAD_UNSAFE`, `STORE_UNSAFE`, `STORE_IND_UNSAFE`, `LOAD_IND_UNSAFE`.

### DiagnosticsCompilerExtension
- Extension for `IReadOnlyDictionary<ErrorCode, string>`: `ValidateAllCodesCovered()` and `TryValidateAllCodesCovered()`. Used to validate custom message providers. According to changelog 0.7.2 these methods are marked as removed, but the file is still present in the code.

---

## API usage examples

*(Code is unchanged; only comments and explanatory text are translated)*

**Disassembling a compilation result:**
```csharp
using Nantuc.VmApplication;
using Nantuc.VmApplication.Extensions.Disassembler;
using var host = VmHostFactory.CreateDefault();
var sources = host.Project.GetSourceFiles();
var comp = host.Project.Compile(sources, 0, optimize: false);
var disasm = comp.Disassemble(codeSize: comp.CodeSize);
foreach (var inst in disasm.Instructions)
    Console.WriteLine($"{inst.Address:X8}: {inst.RawInstruction:X8}  {inst.OpCode}");
foreach (var chunk in disasm.DataChunks)
    Console.WriteLine($"{chunk.Address:X8}: {chunk.Value:X16}  \"{chunk.DecodedString}\"");
Console.WriteLine(comp.DisassembleToString());
Console.WriteLine(comp.DecompileToNanasm(comp.CodeSize)); // compilable Nanasm
```

**Step-by-step debugging with breakpoints:**
```csharp
// ... initialize host and comp ...
using var dbg = new Debugger(vm);
dbg.Load(comp.Program!, loadAddress: 0, startAddress: 0);
dbg.AddBreakpoint(0x00);           // stop at entry to main
dbg.Stopped += s => Console.WriteLine($"STOP: {s}");
var stop = dbg.StepOver();
Console.WriteLine($"after step-over: {stop}");
Console.WriteLine($"  at: {dbg.CurrentInstruction}");
stop = dbg.Continue(stepLimit: 100_000);
if (stop.Reason == DebugStopReason.Breakpoint)
    Console.WriteLine($"  hit bp at 0x{stop.InstructionPointer:X}");
var final = dbg.RunToEnd();
Console.WriteLine($"final: {final.Reason} after {final.StepCount} steps");
// ... read registers and memory ...
```

**Interrupting long execution from another thread:**
```csharp
using var dbg = new Debugger(vm);
dbg.Load(program, 0, 0);
var runner = Task.Run(() => dbg.Continue());     // may run for a long time
Thread.Sleep(200);
dbg.RequestStop();                                // volatile bool, safe
var stop = runner.Result;                         // Reason == UserStop
```
`RequestStop` is the only thread-safe `Debugger` method; the others (`Step`/`Continue`/`Load`) must be called from a single coordinating thread.

**HALT stop -> continue:**
```csharp
var stop = dbg.Continue();
if (stop.Reason == DebugStopReason.Sleeping)
{
    dbg.Wake();                                    // Resume() -> OpCode.WAKE in queue
    stop = dbg.Continue();
}
```

**Continue to a specific function (by its address):**
```csharp
dbg.ContinueTo(address: 0x200);                    // temporary breakpoint at 0x200
// after this, 0x200 is no longer in dbg.Breakpoints
```

**One-line run with diagnostics (synchronous):**
```csharp
using var host = VmHostFactory.CreateDefault();
bool ok = host.RunAndCleanup("int main() { return 0; }", SourceLanguage.NantucC);
var outcome = host.RunAndKeep("""
    int main() {
        int x = 42;
        return x;
    }
    """, SourceLanguage.NantucC);
if (outcome.Success)
{
    var regs = outcome.Device!.GetRegistersSnapshot();
    Console.WriteLine($"r0={regs[RegType.r0]}, steps={outcome.StepCount}");
    if (outcome.FaultInfo.Status != BiosStatus.EndProgram)
        Console.Error.WriteLine($"VM fault: {outcome.FaultInfo.Status} " +
                                $"at IP=0x{outcome.FaultInfo.InstructionPointer:X}");
}
```

**Run with console output via UART (synchronous):**
```csharp
var outcome = host.RunAndKeep(source, SourceLanguage.NantucC, output: Console.Out);
// UART is registered at sector + 1, default encoding is Utf16.
// For Utf8, pass encoding: PortCharEncoding.Utf8.
```

**Async one-line run with diagnostics:**
```csharp
using var host = VmHostFactory.CreateDefault();
bool ok = await host.AsyncRunAndCleanup(
    "int main() { return 0; }", SourceLanguage.NantucC);
var outcome = await host.AsyncRunAndKeep("""
    int main() {
        int x = 42;
        return x;
    }
    """, SourceLanguage.NantucC);
// ... check outcome ...
// Long run with cancellation:
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
var fault = await host.AsyncRunAndKeep(source, SourceLanguage.NantucC, token: cts.Token);
```

**Async device: register, load, direct run (low level):**
```csharp
// ... initialize host and comp ...
var state = host.Emulator.TryRegisterAsyncDevice(
    DeviceSpec.Create(ramSize: RamSize.MB16, name: "async"), sector: 0, out int id);
if (state != IdState.Valid) return;
if (!host.Emulator.TryGetAsyncDeviceContext(id, out var actx)) return;
actx.LoadProgram(comp.Program!, loadAddress: 0);
var fault = await actx.Run(new LaunchOptions(StartAddress: 0));
Console.WriteLine($"status={fault.Status}, ip=0x{fault.InstructionPointer:X}, steps={actx.StepCount}");
```

**Async device: manual step mode:**
```csharp
actx.LoadProgram(comp.Program!, 0);
actx.RunStepMode(0);                              // prepare Step mode, instruction not yet executed
await actx.StepDebug(snapshot =>
{
    // Current implementation: callback is invoked BEFORE the step.
    Console.WriteLine($"before step: ip=0x{snapshot.Registers[RegType.rIP]:X}");
});
await actx.BatchStepDebug(count: 10);
await actx.EndStepMode();
```

**Async device: HALT / Resume:**
```csharp
actx.Pause();                                     // enqueue OpCode.HALT
// ... device sleeps ...
actx.Resume();                                    // enqueue OpCode.WAKE
```

**Async device: RAM snapshot:**
```csharp
if (!actx.IsRunning)
{
    byte[] ram = actx.GetRamAsNewArray(0, 256);
    ulong value = actx.ReadRam<ulong>(0x100);
    Console.WriteLine($"value={value}");
}
```

**I/O output device (UTF-8):**
```csharp
using var host = VmHostFactory.CreateDefault();
var uart = new SynchronousIOStream(Console.Out, PortCharEncoding.Utf8);
host.Emulator.RegisterDevice(uart, name: "UART0", sector: 1);
```

**Queued I/O - does not block the CPU:**
```csharp
var writer = new StreamWriter("output.txt");
var uart = new QueuedIOStream(writer, PortCharEncoding.Utf8);
host.Emulator.RegisterDevice(uart, name: "UART0", sector: 1);
```

**Saving sources into the project:**
```csharp
using Nantuc.VmApplication.Extensions.StdLibraries;
host.Project.SaveFileProject("main.c", "int main() { return 0; }");
host.Project.SaveFileInclude("heap.nanasm", Libraries.heap_nanasm);
```

**Reading RAM after a run (synchronous):**
```csharp
var outcome = host.RunAndKeep("int main() { int x = 42; return x; }", SourceLanguage.NantucC);
if (outcome.Success)
{
    var ram = outcome.Device!.GetRamAsNewArray(0, 256);
}
```

**Reading RAM after a run (asynchronous):**
```csharp
var outcome = await host.AsyncRunAndKeep("int main() { int x = 42; return x; }", SourceLanguage.NantucC);
if (outcome.Success)
{
    var ram = outcome.Device!.GetRamAsNewArray(0, 256);
}
```

**Checking untrusted code before running:**
```csharp
var comp = host.Project.Compile("int main() { return 0; }", 0, optimize: false);
if (!comp.Success) { /* ... */ }
switch (comp.GetOpCodeSafety())
{
    case OpCodeSafety.Safe:
        break;
    case OpCodeSafety.HasUnsafe:
        foreach (var loc in comp.GetUnsafeOpCodes())
            Console.Error.WriteLine($"unsafe {loc.OpCode} at 0x{loc.Ip:X} (offset {loc.Offset})");
        break;
    case OpCodeSafety.Unknown:
        Console.Error.WriteLine("program is truncated or not compiled");
        break;
}
```
`Safe` means "no `*_UNSAFE` opcodes", not "safe". Regular `LOAD` / `STORE` can also access arbitrary addresses. `HasUnsafe`, by contrast, means the code definitely contains unsafe accesses.

---

## User orientation of the module

Medium-high. This is an optional layer on top of the core API.
- If you just want to "run and see" - reference `Nantuc.VmApplication.Extensions` and use `RunAndKeep` / `RunOnce` / `AsyncRunAndKeep`.
- If you are writing an IDE or debugger - use `Debugger` / `Disassembler` / `StringDisassembler` / `InstructionFormatter`.
- If you are writing a game - `SynchronousIOStream` / `QueuedIOStream` for UART.
- If you need a device with its own RAM/CPU or asynchronous control of runs/steps - use `AsyncDeviceContext` or the one-liners `AsyncRun*`.

**What you should do:**
- Use `QueuedIOStream` for non-blocking output (game loop), `SynchronousIOStream` for simple cases.
- For debugging - `DisassembleToString()` (text) or `Disassemble()` (structure).
- To save RAM - `GetRamAsNewArray` (snapshot) and `CopyRamTo` (into a prepared `Span<byte>`).
- Use `SaveFileProject`/`SaveFileInclude` after checking that `localPath` does not contain `..`.
- For your own optimization rules - assign `OptimizationId` via `WithIRPrefix()` / `WithRule()` / `WithASTNodePrefix()` so the prefix matches the built-in ones.
- For debugging - `Debugger` on top of `DeviceContext`: `dbg.Load(program)` -> `dbg.Step()` / `StepOver()` / `StepOut()` / `Continue()`, `dbg.AddBreakpoint(addr)`, `dbg.CurrentInstruction`, `dbg.GetCallStack()`. To stop a long run - `dbg.RequestStop()` from another thread.
- For IDE debugging - subscribe to `dbg.Stopped` to update the registers/stack/RAM panel on every stop.
- For "run to the end" (for example, in CI) - use `dbg.RunToEnd(stepLimit: N)`, not `Continue` (the latter will get stuck on the first breakpoint).
- For typical integer operations and overflow checks - use `imath_nc`, `bitops_nc`, `ovf_nc` instead of hand-written implementations.
- For untrusted code - check `comp.GetOpCodeSafety()` and/or enumerate `comp.GetUnsafeOpCodes()` before loading the VM; this is a cheap static check (`*_UNSAFE` opcodes), but not a sandbox replacement.
- To output from the VM to console/file without manually registering UART - `host.RunAndKeep(source, lang, output: writer)` (UART will be registered at `sector + 1`, default encoding - `Utf16`).
- For a device with its own RAM/processor - `host.Emulator.TryRegisterAsyncDevice(...)` / `TryGetAsyncDeviceContext(...)`, then `AsyncDeviceContext.Run` / `DebugRun` / `RunStepMode`; or the one-liners `host.AsyncRunAndKeep` / `host.AsyncRunOnce` / `host.AsyncRunAndCleanup`.
- For asynchronous manual step-by-step execution - `actx.RunStepMode(start)`, then `await actx.StepDebug(...)` / `BatchStepDebug(...)`, and `await actx.EndStepMode()` when done.
- To control HALT/sleep on an async device - `actx.Pause()` / `actx.Resume()` or `device.WakeProcessor()`.
- To read RAM of a stopped async device - the same `GetRamAsNewArray` / `CopyRamTo` / `ReadRam<T>` extensions for `AsyncDeviceContext`.

**What you should not do:**
- Call `RunAndKeep` multiple times on the same `VmHost` with the same `sector` - the sector will be occupied. Use `sector:` explicitly or `RunOnce`.
- Call `RunAndKeep`/`AsyncRunAndKeep` multiple times on the same `VmHost` with `output != null` without `UnregisterDevice` - the `sector + 1` slot will also be occupied by UART.
- Call synchronous `RunAndKeep` / `RunOnce` / `RunAndCleanup` with `output: null` in the current build - this throws `InvalidOperationException` at the end (`uartId!.Value`). See [What needs to be fixed](#what-needs-to-be-fixed), item 19. As a workaround, pass a `TextWriter` until the bug is fixed.
- Repeatedly call async `AsyncRunAndCleanup`/`AsyncRunOnce` with `output != null` on the same `sector` - UART is not released, and `sector + 1` will "leak". See item 20.
- Use `RunAndKeep` for untrusted code - it registers the VM on the specified sector without a sandbox.
- Expect `RunOutcome.Success` / `AsyncRunOutcome.Success` to reflect only the fact of launch - `Success == (fault.Status == BiosStatus.EndProgram)`. Runtime errors are visible in both `Success` and `FaultInfo`.
- Expect UART registered via `RunAndKeep` to remain available after return - the current implementation unregisters it before returning.
- Use `Libraries.alloc_nc` as a "reference" - it still uses global variables as legacy, and there is a bug in `free` (see [What needs to be fixed](#what-needs-to-be-fixed), item 13).
- Call `Step`/`Continue`/`Load` from different threads for one `Debugger` - it is not thread-safe (except `RequestStop`).
- Expect an exact call stack from `GetCallStack()` - the VM does not store a frame pointer; recovery is heuristic; false positives are possible.
- Rely on `stop.Snapshot.IsSleeping` in `Continue` - the sleep flag comes only from `_stepSnapshot` (after `StepDebug`); when stopping via `RequestStop`, it may be `false` even if the VM is in `HALT`. To detect `HALT`, `stop.Reason == Sleeping` is more reliable.
- Use one `Debugger` for multiple `Load`s - a repeated `Load` throws `InvalidOperationException`.
- Consider `GetOpCodeSafety() == Safe` a guarantee of memory safety. `Safe` means "no `*_UNSAFE`", not "no arbitrary addresses".
- Call `AsyncDeviceContext` methods from multiple threads - the context mode is not thread-safe. Only `AsyncDevice.Stop`, `WakeProcessor`, and `EnqueueExternalCommand` are safe from another thread.
- Expect `AsyncDevice.StepDebug` / `BatchStepDebug` / `DebugRun` to call `onStep` **after** the step - the current implementation calls it **before** the step (snapshot before execution).
- Assume `RunStep(start: null)` means "end of RAM" - the current implementation uses `start ?? 0`; pass an explicit start address.
- Call `AsyncDeviceContext.LoadProgram` / `ResetMemoryRam` while the device is running - they throw `InvalidOperationException`; call `await actx.Stop()` first.

---

## What was fixed in this version

1. `RunAndCleanup`/`RunOnce` (synchronous) now accept `deviceName`, `output`, `encoding` and pass them to `RunAndKeep` - the previous API asymmetry (old item 6 from "What needs to be fixed") has been eliminated.
2. Added `AsyncRunOutcome` and the asynchronous pipeline: `AsyncRunAndKeep` / `AsyncRunAndCleanup` / `AsyncRunOnce` on top of `AsyncDeviceContext`.
3. Added the `AsyncDevice` module (`AsyncDevice`, `AsyncDeviceContext`, `AsyncDeviceExtension`, `ReusableWakeSignal`) - a VM device with its own RAM/CPU, asynchronous step/run, and RAM utilities. See the new API section "Async device".

Remaining issues after this change are tracked in [What needs to be fixed](#what-needs-to-be-fixed); the new ones are item 19 (`uartId!.Value` in synchronous `RunAndKeep`) and item 20 (async UART leak / inconsistent UART lifecycle).

---

## Special notes

**Double pass over the data section**
Both `Disassembler.Disassemble` and `StringDisassembler.Disassemble` split the stream into code and data by `codeSize`. If `codeSize == 0`, the whole stream is considered data. If `codeSize == size`, there is no data section. If the last instruction with `data64` goes beyond `codeSize` (padding + 8 bytes), `pos` after the loop will be `> codeSize`, and the data loop will start from `pos`, not from `codeSize`. The first `pos - codeSize` bytes of the data section are actually the tail of the last instruction and will not be shown as data. `bytesConsumed` in `DisassemblyResult` will still be equal to `pos`.

**Debugger: `_skipBreakpointOnce` and repeated `Continue`**
`Continue` checks two conditions at the beginning:
1. `_skipBreakpointOnce == rIP` -> clears the flag and does not stop at the current address (this is the same breakpoint that fired last time).
2. `HasBreakpoint(rIP)` -> returns `DebugStopReason.Breakpoint` without executing a step.
`StepOneOrFinish` after each `StepDebug` sets `_skipBreakpointOnce = newIp` if there is a breakpoint at the new `rIP`. This gives correct semantics:
Load -> Continue (breakpoint at 0x00 fired) -> Continue (skips 0x00, continues).
Without `_skipBreakpointOnce`, `Continue` -> breakpoint -> `Continue` would loop forever at the same `rIP`.
`ContinueTo(addr)` uses the same logic: adds `addr` to `_breakpoints`, calls `Continue`, removes the breakpoint. If `addr` was already a user breakpoint, it is preserved after the call.

**Debugger: `ProcessorSnapshot` in `DebugStop`**
In `Step`/`StepOver`/`StepOut`/`Continue`, `ProcessorSnapshot` is taken from `_stepSnapshot` (the `StepDebug(onStep)` callback), therefore:
- `IsSleeping` is correct (the VM sets `_isSleeping` before invoking the callback);
- `IsRunning` is correct (the VM clears it before invoking the callback);
- `RawInstruction` is the word at the current `rIP` (after the step).
In the `Continue` branch where the stop occurs before a step (checking the initial IP for a breakpoint), `Snapshot` is built via `BuildSnapshotFromRegisters` - there `IsSleeping == false` always, because `DeviceContext` does not provide a sleep flag. To detect `HALT`, `stop.Reason == Sleeping` is more reliable (this comes only from `_stepSnapshot`).

**Debugger: `GetCallStack` is a heuristic, not an exact stack**
The VM does not store a frame pointer and does not maintain a separate call stack. `GetCallStack` scans `[rSP, RamSize)` for 8-byte values in the range `[ProgramStart, ProgramEnd)` aligned to 4. This finds return addresses pushed onto the stack by the `CALL` instruction, but:
- False positives - local `ulong` values that accidentally fall into the code range.
- Misses - if `CALL` was indirect (`CALL_IND`), the return address is also on the stack; but if the program uses its own manual call stack (like `print_nc`/`alloc_nc`), `rSP` may point elsewhere.
- Order - `frames[0]` is the topmost (closest to the current `rSP`), `frames[N]` is the deepest.
An exact stack requires a frame pointer (which the VM does not have) or a separate call stack in `Processor` (not implemented). The debugger provides only best-effort.

**Debugger: `StepOver` and the return address**
For `CALL` (direct), the instruction length is 12 bytes (4 + 4 padding + 8 immediate), so the return address is `AlignUp(ip + 4, 8) + 8`. For `CALL_IND` (indirect), the length is 4 bytes, the return address is `ip + 4`. This matches §3.2 and §5.6 of the `bytecode.md` document. An error here would cause "falling into" the called function.

**Async device: modes, callbacks before step, HALT**
- `AsyncDeviceContext` has an explicit `Mode` (`Step` / `Continuous` / `None`): `Run` / `DebugRun` set `Continuous` and reset to `None` in `finally`; `RunStepMode` sets `Step`; `Stop` / `EndStepMode` reset to `None`. A conflicting mode throws `InvalidOperationException`.
- `AsyncDevice` itself is not thread-safe; only `Stop`, `WakeProcessor`, and `EnqueueExternalCommand` are safe from another thread. The context is also not thread-safe - use a single coordinating thread.
- `AsyncDevice.StepDebug` / `BatchStepDebug` and `DebugRun` call `onStep` **before** `Step()` in the current implementation. The snapshot is therefore taken before the instruction executes. `DebugRun` also calls `onStep` before checking the step limit. To view after a step, call `await actx.Step()`, then `actx.GetRegistersSnapshot()`.
- HALT/sleep: `AsyncDevice.Step()` calls `_processor.Step()`; if the processor is sleeping, it waits for `ReusableWakeSignal.WaitAsync(_processorPolicy.SleepWaitTimeout)`. `ReusableWakeSignal` captures `Set()` when nobody is waiting; the next `WaitAsync` immediately returns `true`. Re-entering `WaitAsync` immediately returns `true`. Wake via `WakeProcessor()`, `Resume()`, or `Stop()`.
- `RunStep(ulong? start, Action? onLaunch)` resets the processor and launches it at `start ?? 0` (aligned to 8). The XML comment says `null` means "end of RAM", but the current code uses `0`; pass an explicit start address.
- `AsyncDeviceContext.Stop()` in `Step` mode performs `_device.Stop()`, then `await _device.StepDebug(null)` so the processor can observe `BiosStatus.HostStopped`; if the processor is no longer running, `StepDebug` does nothing.

**`Libraries.alloc_nc`**
Block layout:
```text
+0..7    : size | FREE_BIT(bit 0)       - header
+8..15   : next_free (free blocks only) - or start of payload
+16..sz-8: continuation of payload / unused
+sz-8..sz: size | FREE_BIT(bit 0)       - footer (for left coalescing)
```
`payload` starts at `+8`. Minimum block is 24 bytes. `HDR_FTR = 16` (8 header + 8 footer) is added to the aligned `payload` in `alloc`: `need = ((size + 7) & ~7) + HDR_FTR`, but at least `MIN_BLOCK`. On free: `blkMark(b, size, 1)` -> `mergeRight(b)` -> `mergeLeft(b)` -> `blkPush(b)`. On allocation: first-fit over `heapFreeList`, if size is sufficient - `split` (if `csz - need >= MIN_BLOCK`), otherwise `blkMark(curr, csz, 0)` (no split); otherwise allocate via `GetSP()`.
**Known bug in the current version**: at the beginning of `free` there is a line `if (blkFree(b)) return;` **before** the declaration `ulong b = ptr - 8;` - a reference to an undeclared variable. See [What needs to be fixed](#what-needs-to-be-fixed), item 13.
**Historical note**: previously `alloc_nc` stored all state in global variables due to a bug in `FunctionGenerator.GenerateFunction` in the compiler (asymmetric push/pop of saved registers with 3–4 local variables). The bug has been fixed - the workaround is no longer needed, but the current code has not yet been migrated to local variables.

**`Libraries.imath_nc`, `Libraries.bitops_nc`, `Libraries.ovf_nc`**
Three independent libraries based on standard Nantuc C operators - no `#include` and no assembly wrappers:
- `imath_nc` - `imin` / `imax` / `umin` / `umax`, `iclamp` / `uclamp`, `iabs`, `igcd` / `ugcd`, `ipow`, `uisqrt`, `idiv_floor` / `idiv_ceil` / `udiv_round_up`.
- `bitops_nc` - `upopcount` (Kernighan), `uclz` / `uctz` (`0..64`, `64` for zero), `rotl64` / `rotr64` (`n & 63`), `urev64`, `unext_pow2` (`0` - overflow for `x > 2^63`).
- `ovf_nc` - `add_ovf_i32` / `sub_ovf_i32` / `mul_ovf_i32` (for signed 32-bit; `INT_MAX = 2147483647`, `INT_MIN = -2147483647 - 1`), `add_ovf_u64` / `sub_ovf_u64` / `mul_ovf_u64` (for unsigned 64-bit). All return `1` on overflow and `0` otherwise.

**`HostExtensions` and `sector`**
`RunAndKeep` / `RunOnce` / `RunAndCleanup` and their async counterparts accept `sector` (default `0`). If `sector` is occupied by another device, `TryRegisterDevice` / `TryRegisterAsyncDevice` returns an `IdState` other than `Valid`, and the result has `Success == false` with diagnostics `"register vm: {state}"` in `Diagnostics` - without NRE (the safe API is used). If `output != null`, UART is registered at `sector + 1`; if UART registration fails, the VM is rolled back via `UnregisterDevice`, and a result is returned with `Success == false`, `Device == null`, diagnostics `"register uart: {state}"`.
The UART lifecycle is currently inconsistent between synchronous and asynchronous methods:
- Synchronous `RunAndKeep` unconditionally unregisters UART **before returning** via `host.Emulator.UnregisterDevice(uartId!.Value)`. On one hand, this prevents leaking the `sector + 1` slot on repeated calls; on the other hand, it throws `InvalidOperationException` when `output == null` (`uartId` is `null`). In addition, a successful "keep" does not leave UART available afterward. See item 19.
- Synchronous `RunAndCleanup`/`RunOnce` release only the VM - UART has already been released by `RunAndKeep`, so this is correct for the success path, but it is subject to the same `uartId!.Value` bug when `output == null`.
- Async `AsyncRunAndKeep` does not unregister UART at all - it remains registered (which matches the "keep" semantics), but `AsyncRunOnce`/`AsyncRunAndCleanup` unregister only the VM, so UART "leaks" on repeated calls on the same `sector`. See item 20.
Early error return paths inside `RunAndKeep` (registration, context, loading) release both the VM and (if already registered) UART via `if (uartId is int u) host.Emulator.UnregisterDevice(u)` - the same is true for `AsyncRunAndKeep`. Only the final unconditional call in synchronous `RunAndKeep` is wrong.

**`RunOutcome.FaultInfo` and `Success`**
`FaultInfo` is the `ProcessorFault` from `ctx.Run(new LaunchOptions(StartAddress: 0))` (synchronously) or `await ctx.Run(new LaunchOptions(StartAddress: 0), token)` (asynchronously). `Success` equals `fault.Status == BiosStatus.EndProgram`, not "the fact of launch" and not "compilation success". On compilation/registration/loading error, `Success == false`, `Device == null`, `FaultInfo == default(ProcessorFault)`, and the reason is specified in `Diagnostics`. **Important**: `_faultData` in `Processor` is not reset in `LaunchProgramm` - a second `Run` on the same `Device` may return the error from the first run if the first run failed.

**`BytecodeExtension`: truncated program and `fullyScanned`**
`GetOpCodeSafety`/`GetUnsafeOpCodes` iterate over `Program` up to `actualCodeSize = CodeSize ?? Program.Length`, but bounds are checked relative to `Program.Length` (not `actualCodeSize`):
- `pos + 4 > Program.Length` -> parsing stops (for `GetOpCodeSafety` - `Unknown`, for `GetUnsafeOpCodes` - `fullyScanned = false`);
- for opcodes with `HasNeed64IntData`: `nextPos + 8 > Program.Length` -> the same.
Reason: `Program` is a `byte[]`, and truncation means either `Program` is corrupted or `CodeSize` does not match `Program`. In the first case, `actualCodeSize > size` is already filtered as `Unknown`. In the second case, `CodeSize < Program.Length` (a normal situation: the tail of `Program` may contain a data section; `BytecodeExtension` does not scan it because `actualCodeSize` limits the loop, but padding/truncation at the boundary is still checked relative to `Program.Length`).
`UnsafeOpCodeLocation.Offset` is the offset in `Program` (the `CompilationResult.Program` byte array), not in the code section. For a `Program` that matches the code section (`CodeSize == Program.Length`), `Offset` matches the address relative to the start of the program.

**Platform limitations**
- `net10.0`, `<AllowUnsafeBlocks>` is not enabled.
- `Thread.Sleep(1)` in `QueuedIOStream.Flush` - in WAsm this is either a no-op or `PlatformNotSupportedException`. For WAsm, use `SynchronousIOStream`.
- `Channel<byte>` and `Task.Run(DrainAsync)` - work in WAsm, but background tasks may not execute until an explicit `await`.
- `ImmutableArray<T>` - works in AOT/WAsm, but every mutation via `CreateBuilder` allocates memory. For large programs (10k+ instructions), `DisassemblyResult` can consume a lot of memory. For streaming, use `StringDisassembler.Disassemble`.
- `Debugger` - `StepDebug` works in WAsm (one instruction synchronously), but `Continue` / `StepOver` / `StepOut` / `GetCallStack` are synchronous loops that block the current thread. In browser WAsm (single-threaded), this blocks the UI. For an in-browser IDE, move it to a Web Worker or use `Task.Run` with `RequestStop`.
- `AsyncDevice` - async loops use `ValueTask`, `Task.Yield()`, and `ReusableWakeSignal`; `Run` / `DebugRun` / `Step` are awaitable, but the device/context itself is not thread-safe. In browser WAsm, long `Run` loops still occupy the single thread between `await`s; use `Stop`/cancellation and explicit `await` points.

---

## What needs to be fixed

1. **[API/XML] `SaveFileInclude` / `SaveFileProject` - path traversal.**
   - **File:** `Host/ProjectExtension.cs`. `localPath` is not checked for `..` or absolute paths.
   - **Fix:** validate `localPath` (`Path.IsPathRooted` + absence of `..` in segments) or document that the call assumes trusted input.

4. **[API] `Debugger` is one-shot for one `Load`.**
   - **File:** `Debugging/Debugger.cs`. A repeated `Load` throws `InvalidOperationException` so that step mode does not "leak" (`ctx.RunStepMode` without `EndStepMode`).
   - **Fix:** either add `Reset()` (clears step mode, clears breakpoints, but keeps `Context`), or an explicit `Unload()` / `Reload(program)`. For now - a new instance for each run.

5. **[API] `Debugger.ReadRam` is not protected from `IsRunning`.**
   - **File:** `Debugging/Debugger.cs`. Unlike `DeviceContextExtensions.GetRamAsNewArray` / `CopyRamTo` (which throw `InvalidOperationException` when `ctx.IsRunning`), the debugger reads RAM **while stopped** - this is its normal scenario. But if the user calls `ReadRam` from another thread during `Continue`, the data will be race-y.
   - **Fix:** either check `_isStepping` (a flag "`StepDebug` is executing"), or explicitly document this in `<remarks>` (currently only in the README).

6. **[API/XML] `Debugger.StepOut` - heuristic based on `rSP`.**
   - **File:** `Debugging/Debugger.cs`. The semantics "`rSP` became greater than it was" is violated if the function uses `PUSH`/`POP` for temporary values (typical for `print_nc` / `alloc_nc`). In such cases, `StepOut` may exit the function earlier than expected.
   - **Fix:** either document the limitation, or add "call depth" via `GetCallStack` (number of frames) instead of `rSP` - but that is more expensive.

7. **[API] `Debugger.GetCallStack` - best-effort, false positives possible.**
   - **File:** `Debugging/Debugger.cs`. The VM does not store a frame pointer; the stack is recovered by scanning `[rSP, RamSize)` for 8-byte values in the code range. Local `ulong`s that accidentally fall into this range will create false frames.
   - **Fix:** either `<remarks>` with an explicit warning (currently only in the README), or implement a frame pointer in `Processor` (a breaking change for bytecode).

8. **[API] `alloc_nc.free` - reference to `b` before its declaration.**
   - **File:** `StdLibraries/Libraries.cs`. At the beginning of `free(ulong ptr)` there is a line `if (blkFree(b)) return;`, but `b` is declared below (`ulong b = ptr - 8;`). This is a bug - a reference to an undeclared variable.
   - **Fix:** remove the extra line `if (blkFree(b)) return;` (double free is not supported anyway, and the check `if (ptr == 0) return;` already exists), or move it **after** the declaration of `b`: `ulong b = ptr - 8; if (blkFree(b)) return;`.

10. **[API/XML] `AsyncDevice.StepDebug` / `BatchStepDebug` / `DebugRun` call `onStep` before the step.**
    - **File:** `AsyncDevice/AsyncDevice.cs`. The callback receives `_processor.CurrentProcessorSnapshot` **before** `await Step()`, so the snapshot is taken before the instruction executes. This is easy to misinterpret as a snapshot after the step (especially compared to the `Debugger` layer).
    - **Fix:** either move the callback invocation after `await Step()` (if after-step semantics is intended), or keep the current behavior but explicitly document it in XML `<remarks>`; the README already notes this.

11. **[XML] `AsyncDevice.RunStep` - `start: null` does not mean "end of RAM".**
    - **File:** `AsyncDevice/AsyncDevice.cs`. The XML comment says `null` launches from the end of RAM, but the implementation uses `GlobalInit(onLaunch, start ?? 0)`.
    - **Fix:** either change the implementation to use the actual end-of-RAM address, or fix the XML comment to state that `null` means `0`.

12. **[API] `AsyncRunAndKeep` / `AsyncRunOnce` / `AsyncRunAndCleanup` - no early cancellation check, and not all error paths are symmetric to the synchronous variant.**
    - **File:** `Host/HostExtensions.cs`. The async variants do not check `token` before starting the pipeline; the compilation step is synchronous and cannot be cancelled; `AsyncRunAndKeep` runs on `AsyncDeviceContext`, so thread safety is limited by the device context (single coordinating thread). Cancellation during `Run` is observed by the processor loop, but cancelling the compilation step is impossible.
    - **Fix:** call `token.ThrowIfCancellationRequested()` at the beginning of `AsyncRunAndKeep` (and at the entry of the `AsyncRunAndCleanup` / `AsyncRunOnce` wrappers), and document the single-threaded model of `AsyncDeviceContext` in `<remarks>`.

14. **[API] Inconsistent UART lifecycle between synchronous and asynchronous `Run*` variants.**
    - **File:** `Host/HostExtensions.cs`. Synchronous `RunAndKeep` unregisters UART before returning; async `AsyncRunAndKeep` does not. As a result:
      - synchronous: `RunAndKeep` with `output != null` does not leave UART available (which is unexpected for a method with "keep" in its name), but `RunOnce`/`RunAndCleanup` do not leak;
      - asynchronous: `AsyncRunAndKeep` keeps UART, which matches the "keep" name, but `AsyncRunOnce` / `AsyncRunAndCleanup` unregister only the VM - the `sector + 1` slot "leaks" on repeated calls with the same `sector` and `output != null`.
    - **Fix:** choose one model and apply it to both synchronous and asynchronous methods. For example: `RunAndKeep` / `AsyncRunAndKeep` return the UART id (for example, `UartDeviceId` in `RunOutcome` / `AsyncRunOutcome`, or via a separate `out` / return value) and do **not** unregister it; `RunOnce` / `RunAndCleanup` and their async counterparts release both the VM and UART. This gives "keep" semantics for `*AndKeep` methods and no leaks for `*Once` / `*AndCleanup` methods. At minimum, document the chosen behavior.
