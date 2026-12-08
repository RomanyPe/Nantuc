# Nantuc.Kernel - README

> The Nantuc virtual machine kernel: processor, RAM, port bus, device registry, and emulator.
> The only platform layer that uses `unsafe`, `NativeMemory`, `[InlineArray]`, and `ConcurrentQueue`.
> [← Root](../../README.md), [Common](../Nantuc.Common/README.md), [Contracts](../Nantuc.Contracts/README.md)

## Contents
- [About this module](#about-this-module)
- [Local project tree](#local-project-tree)
- [API](#api)
- [API examples](#api-examples)
- [Proximity of the module to the user](#proximity-of-the-module-to-the-user)
- [Special information](#special-information)
- [What to fix](#what-to-fix)

## About this module

`Nantuc.Kernel` is the execution layer. It contains: the processor (`Processor` + `ProcessorSnapshot`), the managed wrapper over native RAM (`MemoryBus` + `NativeMemoryBuffer` + `NativeReadOnlyView`), the port bus (`PortBus`), the device registry (`ManagerDevices`), as well as the "computing device" (`Device`), which owns RAM and the processor and implements `IPortController` from `Contracts`.

This module is the only one in the platform where `unsafe` is allowed (`<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` in `Nantuc.Kernel.csproj`). All native code is in `NativeMemoryBuffer`: `NativeMemory.AllocZeroed`, `NativeMemory.Free`, `byte*`, `Unsafe.ReadUnaligned` / `Unsafe.WriteUnaligned`. The rest of the code works with managed wrappers.

Key roles of the module:
- RAM: `MemoryBus` (checked/unchecked typed operations, `TryPeek*` for side-effect-free diagnostics), `NativeMemoryBuffer` (the native buffer itself, finalizer), `NativeReadOnlyView` (read-only view with checks).
- Processor: `Processor` - `Step()`, `CommandFetch()`, decoding via `InstructionDecoder` from `Common`, `[InlineArray(32)]` registers, `rFL` flags (Z/N/C/OF), external command/status queues. `ProcessorSnapshot` - a snapshot for external observers (`FetchStatus`, `DataFault`).
- Bus and devices: `PortBus`, `ManagerDevices`, `Device` (a partial class: `Device.Execution`, `Device.Step`, `Device.Program`, `Device.Ports`).
- Integration: implements `IPortBus`, `IPortController`, `IReadOnlyNativeBuffer`, `ProcessorSnapshot` from `Contracts`.

The module depends on `Common` (ISA types) and `Contracts` (interfaces). It does not depend on `VmApplication`/`Extension` - the dependency arrow always points inward.

> **0.32.0 state.** The Kernel namespaces were renamed: `BiosSystem` -> `DeviceSystem`, `ControllersData` -> `PortBusSystem`, `Utilities` -> `Managers`. `Processor` now accepts the concrete `PortBus` instead of `IPortBus` (breaking change). `NativeReadOnlyView.Length` now throws `ObjectDisposedException` after `Dispose`, matching the indexer; `ManagerDevices.Count` is a live counter; `Device.TryLoadProgram` throws `ObjectDisposedException` after `Dispose`; `Device.Run`/`DebugRun` validate their arguments before initialization; and `Device.Step` increments `StepCount` with `Volatile.Write` instead of `Interlocked.Increment`. See the root `CHANGELOG.md` for the full list.

## Local project tree

Namespaces by layer, files are flat within them:

```
Nantuc.Kernel/
├── Nantuc.Kernel.csproj               # net10.0, AllowUnsafeBlocks=true, refs Common+Contracts
├── DeviceSystem/
│   ├── Device.cs                      # IPortController: scope (Processor + MemoryBus + ManualResetEventSlim), Dispose/finalizer
│   ├── Device.Execution.cs            # Run/DebugRun/Stop/ClearRegisters/GetLastFault + loops
│   ├── Device.Ports.cs                # ReadPort/WritePort/WakeProcessor/EnqueueExternalCommand
│   ├── Device.Program.cs              # LoadProgram/TryLoadProgram/ResetMemoryRam
│   └── Device.Step.cs                 # RunStep/Step/BatchStep/StepDebug/BatchStepDebug
├── Managers/
│   └── ManagerDevices.cs              # device registry (Dictionary, ODE, slot reuse)
├── PortBusSystem/
│   └── PortBus.cs                     # sector port bus
├── ProcessorSystem/
│   ├── InstructionHelpers.cs              - MaskOf/SignExtend
│   ├── Processor.Arithmetic.cs            - ADD/SUB/INC/DEC/MULT/SHR/SHL/DIV/MOD/AND/OR/XOR/NOT/CASTZ/CASTS
│   ├── Processor.ControlFlow.cs           - JMP/JZ/JNZ/JG/JL/JA/JB/CALL/RET/JMP_IND/CALL_IND/END/HALT
│   ├── Processor.cs                       - fields, ctor, public API, Reset/Launch/InitHeap
│   ├── Processor.Faults.cs                - RecordFaultContext/IsTerminal
│   ├── Processor.Flags.cs                 - CMP/TEST/SetFlags (Z/N/C/OF)
│   ├── Processor.Interrupts.cs            - CommandFetch/ProcessExternalCommandsSlow/ProcessSimulationStatusSlow
│   ├── Processor.Memory.cs                - LOAD/STORE (+unsafe) + Get64IntData(out)
│   ├── Processor.Ports.cs                 - IN/OUT/WAKE_INT
│   ├── Processor.Snapshot.cs              - CurrentProcessorSnapshot (TryPeek*)
│   ├── Processor.Stack.cs                 - PUSH/POP
│   └── Processor.Step.cs                  - the main switch
└── RamSystem/
    ├── MemoryBus.cs                   # checked/unchecked RAM bus + TryPeek*
    ├── NativeMemoryBuffer.cs          # unsafe, NativeMemory, byte*, ReadUnaligned, finalizer
    └── NativeReadOnlyView.cs          # IReadOnlyNativeBuffer, bounds/Dispose checks
```

Organization notes:
- `Processor` is a `sealed partial` and uses `[InlineArray(CountReg)]` (32 × `ulong`) instead of an array: more compact for GC, AOT-friendly.
- `Device` is a `sealed partial`: the logic is split by file; `DeviceScope` owns `Processor`+`MemoryBus`+`ManualResetEventSlim` and releases them.
- `NativeMemoryBuffer` is an `unsafe sealed class`; all native code is only here. `MemoryBus` and `NativeReadOnlyView` work through it.
- `MemoryBus.TryPeekInt32LE`/`TryPeekInt64LE` are snapshot/diagnostic reads: they do not change `_lastStatus`/`_faultData` and return a status.
- `Processor.CurrentProcessorSnapshot` is a **property** (not a method) creating a **new** `ProcessorSnapshot` on every access; a read error lands in `FetchStatus`/`DataFault`, not in an exception.

## API

### Overall picture

Public surface by namespace:

| Type | Namespace | Kind | Purpose |
|---|---|---|---|
| `MemoryBus` | `RamSystem` | `class : IDisposable` | Checked `ReadInt*LE`/`WriteInt*LE`, `*UnSafe` variants, `TryPeekInt32LE`/`TryPeekInt64LE`, `UpdateAndReadStatus`, `FaultData`, `LastStatus`, `NativeReadOnlyBuffer` |
| `NativeMemoryBuffer` | `RamSystem` | `unsafe sealed class : IDisposable` | `NativeMemory.AllocZeroed`, `ReadUInt*`/`WriteUInt*`, indexer, `Clear`, `LoadProgram`, `IsDisposed`, finalizer |
| `NativeReadOnlyView` | `RamSystem` | `class : IReadOnlyNativeBuffer` | `ObjectDisposedException` on `Length` and indexing, `ArgumentOutOfRangeException` on indexing |
| `Processor` | `ProcessorSystem` | `sealed partial class` | `Processor(MemoryBus, PortBus, IProcessorPolicy)`, `Step()`, `LaunchProgramm`, `Reset`, `InitHeap`, `EnqueueBiosStatus`/`EnqueueExternalCommand`, `GetDiagnosticData`, `CopyRegisters`, `CurrentProcessorSnapshot` (property) |
| `ProcessorSnapshot` | `Common` | `readonly struct` | Snapshot: `IsRunning`, `IsSleeping`, a copy of 32 registers, `GetRegister(RegType)`, `RawInstruction`, `DataByInstruction`, `FetchStatus`, `DataFault` |
| `PortBus` | `PortBusSystem` | `sealed class : IPortBus` | Sector bus: `SectorCount`, `PortsOnDevice`, `TotalPorts`, `IsFreeSector`, `RegisterDevice`, `UnregisterDevice`, `ReadPort`, `WritePort`, `WakeProcessor` |
| `Device` | `DeviceSystem` | `sealed partial class : IPortController` | `Run`, `DebugRun`, `RunStep`, `Step`, `BatchStep`, `StepDebug`, `BatchStepDebug`, `LoadProgram`, `TryLoadProgram`, `Stop`, `WakeProcessor`, `EnqueueExternalCommand`, `ReadPort`/`WritePort`, `CopyRegisters`, `GetLastFault`, `ClearRegisters`, `ResetMemoryRam`, `IsRunning`, `StepCount`, `MaxRamSize`, `NativeReadOnlyBuffer` |
| `ManagerDevices` | `Managers` | `class : IDisposable` | `TryAddDevice`, `RemoveDevice`, `ChangeSector`, `GetDevice`, `TryGetDevice`, `GetAllDevices`, `Count`, `CreateDevice`, `PortBus` |

### `MemoryBus` - RAM

Checked methods **do not throw**: on error they return `0` and keep the status that is read via `UpdateAndReadStatus()` (and reset to `Success`). `*UnSafe` variants have no bounds/alignment checks.

| Method | What it does | Checks |
|---|---|---|
| `TryReadInt8LE(ulong)` | reads a byte | upper bound only |
| `TryReadInt16LE`/`TryReadInt32LE`/`TryReadInt64LE` | reads an LE value | alignment by 2/4/8 + bound |
| `TryWriteInt8LE`/`TryWriteInt16LE`/`TryWriteInt32LE`/`TryWriteInt64LE` | writes an LE value | the same |
| `ReadInt8LEUnSafe`/`WriteInt8LEUnSafe`... | no checks | none |
| `TryPeekInt32LE`/`TryPeekInt64LE` | diagnostic reads | alignment + bound, **without** changing `_lastStatus`/`_faultData` |
| `UpdateAndReadStatus()` | returns and resets `_lastStatus` | - |
| `LoadProgram(ReadOnlySpan<byte>, ulong)` | copies a program into RAM | `ArgumentOutOfRangeException` when out of bounds |
| `ClearMemory()` | zeroes the buffer | - |

**Status race:** `_lastStatus` and `_faultData` are neither `volatile` nor lock-protected. `UpdateAndReadStatus` resets the status - the consumer must call it after every checked operation, otherwise the error "sticks". `TryPeek*` does not touch the status.

### `NativeMemoryBuffer` - native buffer

The only `unsafe` class. After `Dispose` all `Read*`/`Write*`/the indexer are **UB**: `_ptrRam` becomes `null`. `LoadProgram` throws `ObjectDisposedException`, `Clear` silently does nothing after `Dispose`, `IsDisposed` returns `true` after release. The finalizer frees the memory if `Dispose` was not called.

- `NativeMemory.AllocZeroed(nuint)` - allocates zeroed memory; on failure - `OutOfMemoryException`.
- `ReadUInt16/32/64` - `Unsafe.ReadUnaligned<T>` + `BitConverter.IsLittleEndian` (on WAsm `IsLittleEndian == true`).
- `this[ulong index]` - `*(_ptrRam + index)`, no checks.
- `LoadProgram(ReadOnlySpan<byte>, ulong)` - `NativeMemory.Copy`; checks `prog.Length > 0` and bounds.
- `Dispose`/`~NativeMemoryBuffer` - `Interlocked.Exchange` on an `int`; repeated calls are safe.

### `NativeReadOnlyView` - read-only view

`IReadOnlyNativeBuffer` from `Contracts`. Both `Length` and the indexer check `IsDisposed` and throw `ObjectDisposedException`; the indexer additionally throws `ArgumentOutOfRangeException` for `index >= Length`. Together with `NativeMemoryBuffer.LoadProgram`, these are the only guarded entry points after `Dispose` - direct `NativeMemoryBuffer` reads, writes, and indexing remain UB.

### `Processor` - processor

| Method / property | Purpose |
|---|---|
| `Step()` | processes queues (`CommandFetch`), reads the 32-bit word at `rIP`, advances `rIP` by 4, calls the opcode handler |
| `LaunchProgramm(ulong)` | resets `_faultData`/`_isSleeping`/`rFL`/`_stackBase`, sets `rIP`, `rSP` (top of RAM aligned by 8), `IsRunning = true` |
| `Reset()` | zeroes registers, `_stackBase`, `_faultData`, clears queues and flags |
| `InitHeap(ulong loadAddress, ulong length)` | `rHP = (loadAddress + length).AlignUp(8)` |
| `InitRegHP(ulong)` | sets `rHP` directly |
| `EnqueueBiosStatus(BiosStatus)` | enqueues a status into `_statusFromSimulation`; `_hasSimulationStatus` first, then `_hasCommand` |
| `EnqueueExternalCommand(uint)` | enqueues a raw word into `_externalCommands`; `_hasExternalCommand` first, then `_hasCommand` |
| `GetDiagnosticData()` | a `ProcessorFault` snapshot |
| `CopyRegisters(Span<ulong>)` | copies 32 registers; throws `ArgumentException` if the buffer is < 32 |
| `CurrentProcessorSnapshot` (property) | a **new** `ProcessorSnapshot` on every access: register copy, `IsRunning`, `IsSleeping`, `RawInstruction`, `DataByInstruction`/`FetchStatus` |
| `IsRunning`/`IsSleeping` | flags (plain field reads) |

Constructor: `Processor(MemoryBus ram, PortBus portBus, IProcessorPolicy processorPolicy)`. Since 0.32.0 the processor is coupled to the concrete `PortBus` (not `IPortBus`), so a custom `IPortBus` implementation cannot be injected into `Processor`; `PortBus` is the only supported bus.

Registers are an `[InlineArray(CountReg)]` of `ulong` (32 × 8 bytes = 256 bytes per instance). `rFL` is a bit field: bit 0 = Zero, bit 1 = Negative, bit 2 = Carry, bit 3 = Overflow; updated **only** by `CMP`/`TEST`.

`Step()` is a `switch` expression over all ~47 opcodes, with `[MethodImpl(AggressiveOptimization)]`. An `Instruction*` handler returns a `BiosStatus`; on `!= Success` it fills `_faultData` (with `ipBefore` - the faulting instruction address), clears `_lastFaultData`, calls `_processorPolicy.ShouldContinue` and `Volatile.Write(_isRunning, ...)`.

**Instruction fetch:** `Step` reads the word through checked `_ram.TryReadInt32LE(ip)`, so `rIP` must be 4-byte aligned and `ip + 4 <= Length`; otherwise `AlignmentFault`/`SegmentationFault` (`FaultData` = the address) is returned and the policy decides whether to continue. Targets of `JMP`/`JZ`/`JNZ`/`JG`/`JL`/`JA`/`JB`/`CALL` are validated only against `target < Length`; target alignment is the program's responsibility.

**64-bit immediate operand:** `Get64IntData(out ulong data)` reads `rIP`, aligns it up to 8, reads a `ulong` through checked `_ram.TryReadInt64LE`, then **assigns `rIP = aligned_ip + 8`** (only on success). On error `rIP` stays after the 4-byte word, and `FaultData` = the immediate address.

### `ProcessorSnapshot` - state snapshot

Created by the **property** `Processor.CurrentProcessorSnapshot`. Contains `IsRunning`, `IsSleeping`, a copy of 32 registers, and `GetRegister(RegType)`. `RawInstruction`/`DataByInstruction` are the word at `rIP` and the immediate (if the opcode needs one), `FetchStatus` is the fetch status, `DataFault` is the faulting address (0 on success). The snapshot does not throw: an unknown opcode or an out-of-bounds access is reflected in `FetchStatus`/`DataFault`.

### `PortBus` - sector port bus

- The address is split into a "sector" (`address >> DeviceShift`) and an "offset" (`address & OffsetMask`).
- `RegisterDevice(IPortUse, uint)` - `IPortUse`, not `IPortController`; `ArgumentNullException` on `null`, `false` - sector busy/out of range.
- `ReadPort` returns `ReadPortResult(Data, Status)`; `Status = NullDeviceInput` if there is no device at the address.
- `WritePort` returns a `BiosStatus`: `Success` or `NullDeviceOutput`.
- `WakeProcessor` - `bool`; wakes the device at **any** address in its sector (the offset is ignored).
- `RegisterDevice`/`UnregisterDevice` manipulate the `_devices` array directly; **there is no thread safety** (see the type `<remarks>`).

### `Device` - computing device

Owns a `MemoryBus` + `Processor` + `byte[] _ioMemory` + `ManualResetEventSlim _wakeSignal` packed into a `DeviceScope`. Implements `IPortController`, so it can be registered on `PortBus` via `ManagerDevices.TryAddDevice`.

| Method | Purpose |
|---|---|
| `Run(ulong startIndex, long? stepLimit, bool showTimer, Action?, Action<TimeSimulationResult>?)` | blocking run until completion/failure; `stepLimit` - step limit -> `InfinityLoop`; a negative limit is `ArgumentOutOfRangeException` **before** `GlobalInit` |
| `DebugRun(ulong start, long stepLimit, int delay, Action?, Action<ProcessorSnapshot>?, Action?)` | run with a delay (ms) and a per-step callback; negative `stepLimit`/`delay` throw before `GlobalInit` |
| `RunStep(ulong? start, Action?)` | initialization without starting the loop; `start ?? 0` - if `null`, `rIP` is set to `0` (the end of RAM is only used for `rSP` in `LaunchProgramm`) |
| `StepDebug(Action<ProcessorSnapshot>?)` / `BatchStepDebug(int, Action<ProcessorSnapshot>?)` | manual steps; the callback receives `Processor.CurrentProcessorSnapshot` **before** the step |
| `Step()` / `BatchStep(int)` | manual steps; `BatchStep` with a negative `count` throws; `StepCount` grows only while the processor is running and not sleeping |
| `LoadProgram(ReadOnlySpan<byte>, ulong)` / `TryLoadProgram` | load + `Processor.InitHeap` (`rHP = (loadAddress + programLength).AlignUp(8)`); `LoadProgram` throws `InvalidOperationException` when out of bounds, `TryLoadProgram` returns `false`; both throw `ObjectDisposedException` after `Dispose` |
| `Stop()` / `WakeProcessor()` / `EnqueueExternalCommand(uint)` | from another thread: `Enqueue*` + `_wakeSignal.Set()` |
| `CopyRegisters` / `GetLastFault` / `ResetMemoryRam` / `ClearRegisters` | snapshots/reset |
| `ReadPort` / `WritePort` | bounds-checked without exceptions - return `0`/ignore when outside `_ioMemory.Length` |
| `IsRunning` / `StepCount` / `MaxRamSize` / `NativeReadOnlyBuffer` | state and direct RAM view |
| `Dispose()` / `~Device()` | releases the `DeviceScope` (RAM + event); repeated/concurrent `Dispose` is safe thanks to `Interlocked` |

`Stop`/`WakeProcessor`/`EnqueueExternalCommand` are the only methods that are safe from another thread (they use `Enqueue*` + `_wakeSignal.Set()`). `Run`/`DebugRun`/`Step`/`BatchStep`/`Dispose` are not: releasing RAM while the loop runs is a use-after-free.

### `ManagerDevices` - registry

- `CreateDevice(RamSize, IProcessorPolicy)` - a new `Device` (not registered).
- `TryAddDevice` - `IdState.Valid` on success; otherwise `NotAssigned` (registry full), `SectorBusy` (sector busy), `NoFreeSlot` (no slot and no ID), `Rejected` (`PortBus.RegisterDevice` returned `false`). **On any `IdState` failure `device` is disposed**; `out int id` receives `-1`/`-2`/`-3`/`-4`. If the registry itself is disposed, the passed `device` is disposed and `ObjectDisposedException` is thrown. `null` - `ArgumentNullException`.
- Slots (`DeviceEntry`) are reused: `IsFreed = true` keeps the `Id`, so a re-registered device keeps its id.
- `Count` - a live counter (`_liveCount`) incremented on `TryAddDevice` and decremented on `RemoveDevice`; there is no O(n) recount.
- `GetAllDevices` - a new `DeviceInfo` list sorted by `Id` (allocates and sorts on every call).
- `GetDevice(int)` / `TryGetDevice<T>(int, out T?)` - by `Id`; `TryGetDevice` requires `where T : class, IPortController`.
- `RemoveDevice`/`ChangeSector` - unregister/re-register on `PortBus`; `ChangeSector` rejects another occupied sector or an out-of-range sector and leaves the device untouched.
- `Dispose` unregisters all devices from `PortBus`, disposes controllers, clears the dictionary; repeated/concurrent calls are safe (`Lock` + flag).
- All public members after `Dispose` (except `Dispose`) throw `ObjectDisposedException`.

## API examples

**Minimal run:**

```csharp
using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.DeviceSystem;
using Nantuc.Kernel.Managers;

using var manager = new ManagerDevices(PortSize.KB64, DevicePortSize.B64);

using Device device = manager.CreateDevice(RamSize.MB16, IProcessorPolicy.Default);

byte[] program = [/* bytes: 32-bit instruction words */];
device.LoadProgram(program, loadAddress: 0x0);

ProcessorFault fault = device.Run(
    startIndex: 0,
    stepLimit: 10_000,
    showTimer: true,
    onLaunch: () => Console.WriteLine("start"),
    onEnd: r => Console.WriteLine($"steps={r.Steps}, elapsed={r.Elapsed}"));

Console.WriteLine($"{fault.Status} @ 0x{fault.InstructionPointer:X}");
```

**Step-by-step execution in debug mode:**

```csharp
device.RunStep(start: 0, onLaunch: null);

device.StepDebug(step => Console.WriteLine($"IP=0x{step.GetRegister(RegType.rIP):X}"));
device.BatchStepDebug(3, onStep: null);
```

**Quick step-by-step execution:**

```csharp
device.RunStep(start: 0, onLaunch: null);

device.Step();
device.BatchStep(3);
```

**Registering an external device:**

```csharp
public sealed class MyDevice : IPortController
{
    public byte ReadPort(ulong offset) => 0;
    public void WritePort(ulong offset, byte value) { /* ... */ }
    public void WakeProcessor() { /* ... */ }
    public void Dispose() { /* ... */ }
}

IdState state = manager.TryAddDevice(new MyDevice(), "my-dev", sector: 0, out int id);
if (state != IdState.Valid)
    Console.Error.WriteLine($"register failed: {state} (id={id})");
```

**Direct RAM read:**

```csharp
IReadOnlyNativeBuffer ram = device.NativeReadOnlyBuffer;
nuint n = (nuint)Math.Min((ulong)ram.Length, 64UL);
for (nuint i = 0; i < n; i++)
    Console.Write($"{ram[i]:X2} ");

// !! after device.Dispose() both Length and indexing throw ObjectDisposedException
```

**Checked read through MemoryBus (inside your own handler):**

```csharp
ulong addr = 0x10;
uint value = memoryBus.TryReadInt32LE(addr);
BiosStatus st = memoryBus.UpdateAndReadStatus();
if (st != BiosStatus.Success)
    Console.Error.WriteLine($"{st} @ 0x{memoryBus.FaultData:X}");
```

**Diagnostic read without changing the status:**

```csharp
if (memoryBus.TryPeekInt32LE(ip, out uint inst) == BiosStatus.Success)
    Console.WriteLine($"0x{inst:X8}");
```

## Proximity of the module to the user

Medium (higher than `Common`/`Contracts`, lower than `VmApplication`).

- A device-extension author works with `ManagerDevices`/`Device`/`PortBus` - that is their main API.
- A `VmApplication` user does not import this layer directly, but `Device.Run`/`DebugRun` are called from `VmApplication`.
- A compiler author does not work with this layer - only with `Common`/`Contracts`.

**Do:**
- Use `ManagerDevices.CreateDevice` + `Device.Run` instead of creating `Device`/`Processor`/`MemoryBus` manually.
- After every checked `MemoryBus` operation call `UpdateAndReadStatus()`; the status is reset.
- Use `TryPeek*` for diagnostics - it does not reset the status and does not spoil `FaultData`.
- Remember that `ReadPort`/`WritePort` in `Device` **do not throw** - out-of-range gives `0`/ignore, not an exception.
- Call `Stop`/`WakeProcessor`/`EnqueueExternalCommand` from another thread, and `Run`/`Step`/`BatchStep`/`Dispose` only from a single coordinator thread.
- After `device.Dispose()`, read RAM only through a previously saved `IReadOnlyNativeBuffer` - its `Length` and indexer throw `ObjectDisposedException`, not UB. Calling `device.NativeReadOnlyBuffer` after dispose is already invalid (NRE).
- `Processor.CurrentProcessorSnapshot` (property) returns a new `ProcessorSnapshot`; it can be saved and used after the next step.

**Don't:**
- Rely on `_lastStatus` between operations without `UpdateAndReadStatus` - the status "sticks".
- Read/write `_ioMemory`/`NativeMemoryBuffer` directly from another thread while `Run` is active.
- Register/unregister devices (`RegisterDevice`/`UnregisterDevice`/`ChangeSector`) while `Device.Run` is active - there is no synchronization.
- Use `NativeMemoryBuffer` directly after `Dispose` - UB, not an exception (only `LoadProgram` and `NativeReadOnlyView` are protected).
- Keep an `IReadOnlyNativeBuffer` obtained from `Device.NativeReadOnlyBuffer` after `Dispose()` of the device - `ObjectDisposedException` on the next indexing.
- Expect `GetDiagnosticData()` to be reset by `Processor.Reset()`: `Reset()` **does** reset `_faultData`, but `GetLastFault()` after `Stop()` may return `HostStopped`.

## Special information

### WAsm / cross-platform

| Aspect | Status | Comment |
|---|---|---|
| WAsm build | !!️ | Builds for `browser-wasm` without csproj changes, but `Device.Run`/`DebugRun` are synchronous blocking methods. On single-threaded WAsm they block the UI thread. Requires a Web Worker or an async loop. |
| `NativeMemory` | !!️ | `NativeMemory.AllocZeroed`/`Free`/`Clear` work on WAsm (emscripten linear memory). But a 2 GiB allocation (`RamSize.GB2`) in a browser will almost certainly throw `OutOfMemoryException` - the WAsm linear-memory limit is ~4 GiB for the whole process, with fragmentation. `MemoryBus`/`Device` do not check this limit. |
| `unsafe` / `byte*` | - | `NativeMemoryBuffer` is `unsafe`; WAsm supports pointers. `Unsafe.ReadUnaligned`/`WriteUnaligned` work. |
| `stackalloc` / `InlineArray` | - | `stackalloc` is not used on hot paths except `Processor.CurrentProcessorSnapshot` (32 × 8 bytes per access). `[InlineArray(32)]` in `Processor` is compile-time, AOT-friendly. |
| `Interlocked` / `Volatile` | !!️ | `Interlocked.Exchange` in `MemoryBus.Dispose`/`Device.Dispose`/`NativeMemoryBuffer.Dispose`, `Volatile.Read/Write` in `Processor`/`NativeMemoryBuffer` - on single-threaded WAsm these are no-ops, but the code works. With threaded WAsm - atomic. |
| `ConcurrentQueue<T>` | - | Two queues in `Processor` (`_externalCommands`, `_statusFromSimulation`). On single-threaded WAsm - just a queue; with threads - lock-free. |
| `ManualResetEventSlim.Wait(...)` | !!️!!️ | In `Device.ProcessorSleepWait` - `_wakeSignal.Wait(_processorPolicy.SleepWaitTimeout)` (15 ms) blocks the current thread when `IsSleeping`, then `Reset()`. In a browser - UI block; on multithreaded WAsm/ARM - a signal-loss window. |
| `Thread.Sleep(delay)` | !!️!!️ | `RunSimulationLoopDebug` - `Thread.Sleep(delay)`. In a browser - UI block. |
| `Stopwatch` | - | `Run` with `showTimer: true` uses `Stopwatch.GetTimestamp()`/`GetElapsedTime`; works on WAsm. |
| `IFileService` | n/a | There is no such interface in this set of files. |
| `Regex` / trimming | - | No Regex; no reflection, `Type.GetType`, `Activator.CreateInstance`, `dynamic`. Trimming-friendly. |
| AOT | - | No `Expression.Compile`, `MakeGenericMethod`/`MakeGenericType`. The opcode `switch` in `Step` is AOT-friendly. The only generic code is `TryGetDevice<T>`. |

**Bottom line:** the code builds for WAsm and AOT, but the **synchronous blocking execution model** (`Run`, `Thread.Sleep`, `ManualResetEventSlim.Wait`) is unsuitable for browser-WAsm in single-threaded mode. `NativeMemory.AllocZeroed` works, but large `RamSize` values (≥ `MB512`–`GB1`) risk `OutOfMemoryException`. For browser production - Web Worker + async loop + RAM ≤ ~256 MiB.

### `Processor.Step` - processing order

1. `CommandFetch()`: `Volatile.Read(ref _hasCommand)` - if `true`, **first** `Volatile.Write(ref _hasCommand, false)`, then `ProcessExternalCommandsSlow`/`ProcessSimulationStatusSlow`.
2. If `!Volatile.Read(ref _isRunning) | Volatile.Read(ref _isSleeping)` - exit (`|`, not `||`).
3. `ip = rIP`; `ipBefore = ip`; `rawInst = _ram.TryReadInt32LE(ip)`; `dat = _ram.UpdateAndReadStatus()`.
4. If `dat != Success` - `RecordFaultContext(dat, _ram.FaultData)`; otherwise `opCode = GetOpCode(rawInst)`, `rIP += 4`, `switch` on the opcode -> `BiosStatus`.
5. If `dat != Success` - `_faultData = new(dat, _lastFaultData, ipBefore, opCode)`, `_lastFaultData = 0`, `Volatile.Write(ref _isRunning, !IsTerminal(dat) && _processorPolicy.ShouldContinue(_faultData))`.

`ProcessExternalCommandsSlow` clears `_hasExternalCommand` **before** draining the queue and re-sets the flag if the queue is still non-empty; `ProcessSimulationStatusSlow` does the same for `_hasSimulationStatus`. `ExecuteExternalCommand` understands only `END`/`HALT`/`WAKE` and silently ignores other commands.

### `rFL` flags and branches

`ZeroFlagSet` - `(rFL & 1) != 0`; `NegativeFlagSet` - `(rFL & 2) != 0`; `CarryFlagSet` - `(rFL & 4) != 0`; `OverflowFlagSet` - `(rFL & 8) != 0`. `CMP` sets Z/N/C (borrow `v1 < v2`)/OF (`((v1 ^ v2) & (v1 ^ res)) >> 63`); `TEST` sets only Z/N and clears C/OF. `JG` - `!Z & (N == OF)`, `JL` - `N != OF`; `JZ`/`JNZ` - `Z`/`!Z`; `JA` - `!C & !Z`, `JB` - `C`. `rFL` is reset to `0` in `LaunchProgramm`.

### Stack and heap

`rSP` is initialized in `LaunchProgramm` as `_ram.Length & ~0x7UL`; `rHP` - in `Processor.InitHeap` as `(loadAddress + programLength).AlignUp(8)` (called from `Device.LoadProgram`). `PUSH`/`CALL` check `rSP < 8`, decrease by 8 and check the collision `rHP >= sp` **before** the write; `POP`/`RET` increase by 8. `RET` checks `sp >= _stackBase` (empty stack -> `StackUnderflow`) and `returnAddress < Length`. `_stackBase` is reset in `Processor.Reset`.

### Thread safety

- `Processor.Step`/`LaunchProgramm`/`Reset`/`InitHeap` are not thread-safe.
- `EnqueueBiosStatus`/`EnqueueExternalCommand` are safe from another thread (queue + `Volatile.Write`); the flag write order is fixed, but `Reset` can lose a command that arrives during the drain.
- `Device.Stop`/`WakeProcessor`/`EnqueueExternalCommand` are safe (they delegate to `Processor` + `_wakeSignal.Set()`); after `Dispose` they throw NRE rather than ODE.
- `PortBus.RegisterDevice`/`UnregisterDevice` are not thread-safe.
- `ManagerDevices` is not thread-safe, except for the idempotent `Dispose` (see `<remarks>`).
- `MemoryBus` is not thread-safe (`_lastStatus`/`_faultData` without synchronization); `TryPeek*` too.
- `NativeMemoryBuffer.Dispose` uses `Interlocked.Exchange` and is repeatable; `Read*`/`Write*`/the indexer after `Dispose` are UB.
- `Processor.CurrentProcessorSnapshot` is not thread-safe (it reads registers without synchronization with `Step`); `_faultData` is also read without `Volatile`.

### Platform limits

- Target framework: `net10.0`; `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`.
- `unsafe` - only in `NativeMemoryBuffer`; `MemoryBus`/`PortBus`/`Processor`/`Device` are managed.
- `[MethodImpl(AggressiveInlining)]`/`[AggressiveOptimization]` - JIT-oriented; the AOT/WAsm inliner behaves differently.
- `Nullable=enable`, `ImplicitUsings=enable`.

### What this module does not do

- Does not implement `IFileService` - it only works with RAM and ports.
- Does not expose an async API - everything is synchronous (`Run`, `Step`, `BatchStep`).
- Does not manage the process lifecycle - that is `VmApplication`.
- Does not parse `.bin`/`.nanas` bytecode - it only executes 32-bit words via `Processor.Step`.

## What to fix

### Correctness and dangerous spots

1. **`Device.Dispose` does not wait for the loop to stop.** `DeviceScope.Dispose` enqueues `HostStopped` and immediately disposes `_wakeSignal` and RAM; if `Run`/`DebugRun` is executing on another thread this is a use-after-free, and `Stop()` may call `Set()` on an already-disposed event (`ObjectDisposedException`). Needs an explicit "dispose only after stop" contract or a wait for `IsRunning == false` with a timeout.

2. **`Processor.Step`: a policy can spin on fetch faults.** If `IProcessorPolicy.ShouldContinue` returns `true` for a fetch `SegmentationFault`/`AlignmentFault`, `rIP` does not advance - `Run` without a `stepLimit` loops on the same address. Fetch errors should be terminal (or counted by the limit).

3. **`Device` behaves differently after `Dispose`.** `LoadProgram`/`Run`/`DebugRun`/`TryLoadProgram` throw `ObjectDisposedException`, while `Step`, `Stop`, `WakeProcessor`, `CopyRegisters`, `GetLastFault`, `IsRunning`, `MaxRamSize`, `NativeReadOnlyBuffer` throw `NullReferenceException`; `ReadPort`/`WritePort`/`StepCount` keep working. Needs a single `ThrowIfDisposed()` in all public entry points.

4. **`MemoryBus` after `Dispose` throws NRE.** `Length`, `NativeReadOnlyBuffer`, `Read*`, `Write*`, `LoadProgram`, `ClearMemory`, `TryPeek*` dereference `_memory` (set to `null` by `Dispose`). Needs `ObjectDisposedException` (or explicit UB documentation).

5. **`NativeMemoryBuffer`: inconsistent `Dispose` contract.** `LoadProgram` throws ODE, `Clear` silently skips, the indexer/`Read*`/`Write*` are UB. `IsDisposed` and the finalizer are correct. Needs one contract.

6. **`Processor.Reset` can lose commands in a race.** Queues are drained with `TryDequeue` loops and then the flags are cleared without `Volatile`: an `Enqueue*` between the drain and the clear loses the command. Needs a lock or a documented single-thread restriction.

7. **Mixed memory model in `Processor`.** `IsRunning`/`IsSleeping` are read as plain fields although written with `Volatile.Write`; `_faultData`/`_hasCommand` are written without barriers; so are `LaunchProgramm`/`Reset`. Works on x86, no guarantees on ARM/threaded WAsm.

8. **`LaunchProgramm` does not clear the queues** (unlike `Device.GlobalInit`, which calls `Reset`); a public `Processor.LaunchProgramm` after `HALT`/`Stop` keeps old commands/statuses.

9. **`Device.ProcessorSleepWait`: signal-loss window.** `Wait(timeout)` + `Reset()`: a `Set()` from `Stop`/`WakeProcessor` between the `Wait` return and `Reset` is lost (up to 15 ms). Needs a `Wait` loop on `IsSleeping` or an auto-reset event.

10. **`Device` does not check `Dispose`** in `Stop`/`WakeProcessor`/`EnqueueExternalCommand`/`Step*`/`BatchStep*`/`CopyRegisters`/`GetLastFault`/`ResetMemoryRam`/`ClearRegisters`; they fail with NRE instead of ODE.

11. **`RunStep` sets `IsRunning = true`**, so a later `Run` throws `ThrowIfRun`. This should be documented (or `RunStep` should not count as a run).

12. **`onStep` is invoked before the step.** `StepDebug`/`BatchStepDebug`/`RunSimulationLoopDebug` take the snapshot before `Step()`, while the names/XML say "after"; `RunSimulationLoopDebug` also snapshots before the limit check (no callback after the last step, but an extra one before the first). Fix the contract.

13. **`onLaunch` is invoked before `Reset()`** - the callback sees the state of the previous run.

14. **`Device.GetLastFault` after `Stop`** may return `HostStopped`: `Stop` enqueues the status and the next `Step` processes it even if the program has already finished.

15. **`ExecuteExternalCommand` silently ignores unknown opcodes** - no fault, no diagnostics.

16. **`ProcessSimulationStatusSlow` writes `OpCode = 0`** (`NOP`) into `ProcessorFault`, losing the real opcode; `FaultData` for such statuses is `_lastFaultData` (usually 0).

### API and contracts

17. **`ManagerDevices.TryAddDevice`: incomplete XML** - `<param name="device">` has no proper description, there are no `<param>` tags for `name`/`sector`/`id` and no `<returns>`; it should state explicitly that on **any** failure the device is disposed and that a disposed registry throws after disposing the argument.

18. **`ManagerDevices.Dispose` is claimed to be concurrently idempotent**, but `TryAddDevice` checks `_disposed` outside `_disposeLock`: a device can be added to an already-cleared dictionary and never disposed. The check and the add must share the lock.

19. **`ManagerDevices.FindFreeSlot` is a linear scan** over the dictionary; with many devices a free-slot queue is better.

20. **`PortBus` allows the same `IPortUse` in several sectors**; `UnregisterDevice` does not check ownership. This is convenient for `ChangeSector`, but the contract is undocumented.

21. **`Processor` now requires the concrete `PortBus`** instead of `IPortBus` (breaking change in 0.32.0). This removes the ability to inject a custom `IPortBus` into `Processor` and makes the processor harder to test in isolation; keep the constructor on the interface unless `PortBus`-specific members become necessary.

22. **`Device.LoadProgram` throws `InvalidOperationException` for an out-of-range address**, while `MemoryBus.LoadProgram` throws `ArgumentOutOfRangeException` for the same condition. Unify the exception type (or document both contracts).

23. **`Processor.InitHeap` does not check `loadAddress + length <= Length`** - a public call can set `rHP` beyond RAM.

### Documentation

24. **XML documentation is incomplete:** `Processor.Step`, `LaunchProgramm`, `Reset`, `InitHeap`, `Enqueue*`, `CopyRegisters`, `GetDiagnosticData`, `InitRegHP`, `IsRunning`, `IsSleeping`, `CurrentProcessorSnapshot`; `Device` (`IsRunning`, `StepCount`, `MaxRamSize`, `NativeReadOnlyBuffer`, `Step`, `BatchStep`, `RunStep`, `StepDebug`, `BatchStepDebug`); `ManagerDevices` (ctor, `TryAddDevice`); `MemoryBus.TryPeekInt64LE`, `LastStatus`. Enable `GenerateDocumentationFile` + `CS1591`.

25. **`Nantuc.Kernel.csproj`:** `<TargetFrameworks>` with a single TFM; no `GenerateDocumentationFile`/`WarningsAsErrors` for CS1570/CS1572/CS1573/CS1574 - XML drift is not caught by the build.

### Tests and performance

26. **Kernel tests now live in `tests/Nantuc.VmApplication.Tests/Kernel`** (`ProcessorTests`, `MemoryBusTests`, `PortBusTests`, `ManagerDevicesTests`, `DeviceTests`), plus `NanasmEncoderCompatibilityTests`, which checks byte-for-byte parity between `ProgramBuilder` and the textual nanasm assembler. They cover instruction execution, flags/branches, stack/`CALL`/`RET`, faults, snapshots, checked RAM access, sector math, ids/slot reuse, and dispose contracts. Still uncovered: `NativeMemoryBuffer` finalizer, `Processor.Reset`/`Dispose` races, and WAsm/AOT behavior.

27. **`Processor.Step` is the riskiest member** (cyclomatic 55, MI 27.4 per `docs/Metrics/METRICS-Nantuc.Kernel.md`): `CommandFetch` is extracted, but the dispatch is still large; watch the metric and coverage.

28. **`ManagerDevices.GetAllDevices`** sorts and allocates a list on every call - for frequent polling a cache/`IReadOnlyList` is needed.

29. **`Device.StepCount` is a plain `long` read via `Volatile.Read`**, while the increment is `Volatile.Write(_stepCounter + 1)` (not atomic). It is a monotonic counter for a single coordinator thread, not a thread-safe metric; do not use it for cross-thread synchronization.
