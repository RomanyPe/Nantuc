# Nantuc.Kernel - README

> The Nantuc virtual machine kernel: processor, RAM, port bus, device registry, and emulator.
> The only platform layer that uses `unsafe`, `NativeMemory`, fixed-size register storage, and `ConcurrentQueue`.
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

`Nantuc.Kernel` is the execution layer. It contains: the processor (`Processor` + `ProcessorSnapshot`), the managed wrapper over native RAM (`MemoryBus` + `NativeMemoryBuffer` + `NativeReadOnlyView`), the port bus (`PortBus`), the device registry (`ManagerDevices`), the shared device core (`DeviceCore`, which owns `MemoryBus`, `Processor` and the I/O byte array), and the blocking "computing device" (`Device`), built on `DeviceCore` and implementing `IPortController` from `Contracts`. `AsyncDevice` in `Nantuc.VmApplication.Extension` is built on the same `DeviceCore`.

This module is the only one in the platform where `unsafe` is allowed (`<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` in `Nantuc.Kernel.csproj`). Native memory lives in `NativeMemoryBuffer`: `NativeMemory.AllocZeroed`, `NativeMemory.Free`, `byte*`, `Unsafe.ReadUnaligned` / `Unsafe.WriteUnaligned`. The processor's register file is a `fixed ulong[32]` inside `unsafe struct ArrayRegisters` (`Processor.cs`). The rest of the code works with managed wrappers.

Key roles of the module:
- RAM: `MemoryBus` (checked `TryRead*`/`TryWrite*` and unchecked typed operations, `TryPeek*` for side-effect-free diagnostics), `NativeMemoryBuffer` (the native buffer itself, finalizer), `NativeReadOnlyView` (read-only view with checks and `CopyTo` overloads).
- Processor: `Processor` - `Step()`, `CommandFetch()`, decoding via `InstructionDecoder` from `Common`, a fixed 32 × `ulong` register buffer, `rFL` flags (Z/N/C/OF), external command/status queues, `Abort()`/`IsAborted`. `ProcessorSnapshot` - a snapshot for external observers (`FetchStatus`, `DataFault`).
- Bus and devices: `PortBus`, `ManagerDevices`, `DeviceCore`, `Device` (a partial class: `Device.Execution`, `Device.Step`, `Device.Program`, `Device.Ports`).
- Integration: implements `IPortBus`, `IPortController`, `IReadOnlyNativeBuffer` from `Contracts`. `IReadOnlyNativeBuffer.CopyTo` overloads are implemented by `NativeReadOnlyView`; the convenience helpers (`ToArray`, stream/array `CopyTo`, typed `Read<T>`, `TryCopyTo`) are `ReadOnlyNativeBufferExtensions` in `Nantuc.VmApplication.Extension`.

The module depends on `Common` (ISA types) and `Contracts` (interfaces). It does not depend on `VmApplication`/`Extension` - the dependency arrow always points inward.

> **State after 0.44.0.** `Device.Run`/`DebugRun` return `ProcessorResult(Fault, Elapsed, Steps)`; `TimeSimulationResult` and the `onLaunch`/`onEnd` callbacks were removed (0.36.0). `Device` and `AsyncDevice` share the new `DeviceCore` (RAM + processor + I/O bytes); `Device` keeps the wake signal and the execution loops (0.38.0). `Processor.Abort()`/`IsAborted` make an abort irreversible (0.42.0). `MemoryBus`'s native buffer and cached length are `readonly`; `MemoryBus` checked access uses the `TryRead*`/`TryWrite*` bool pattern again and alignment checks were restored in 0.44.0. `IReadOnlyNativeBuffer` gained `CopyTo` overloads (0.40.0). `DeviceCore` throws `ObjectDisposedException` for its guarded members. `Run`/`DebugRun` cache `StepCount` in a local and flush it every 4096 non-sleeping steps, on sleep and at loop end (0.42.2). `ManagerDevices` no longer disposes a rejected device (0.42.0). Earlier 0.32.0 breaking changes (namespace renames, `Processor` takes the concrete `PortBus`) still apply. See the root `CHANGELOG.md` for the full list.

## Local project tree

Namespaces by layer, files are flat within them:

```
Nantuc.Kernel/
├── Nantuc.Kernel.csproj               # net10.0, AllowUnsafeBlocks=true, refs Common+Contracts
├── DeviceSystem/
│   ├── Device.cs                      # IPortController: DeviceCore + wake signal + cached Processor, Dispose/finalizer
│   ├── DeviceCore.cs                  # shared core: MemoryBus + Processor + I/O byte array; Abort/Dispose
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
│   ├── Processor.cs                       - fields, ctor, public API, Reset/Launch/InitHeap/Abort
│   ├── Processor.Faults.cs                - RecordFaultContext/IsTerminal
│   ├── Processor.Flags.cs                 - CMP/TEST/SetFlags (Z/N/C/OF)
│   ├── Processor.Interrupts.cs            - CommandFetch/ProcessExternalCommandsSlow/ProcessSimulationStatusSlow
│   ├── Processor.Memory.cs                - LOAD/STORE (+unsafe) + Get64IntData(out)
│   ├── Processor.MpscRingBuffer.cs        - MpscRingBuffer
│   ├── Processor.Ports.cs                 - IN/OUT/WAKE_INT
│   ├── Processor.Snapshot.cs              - CurrentProcessorSnapshot (TryPeek*)
│   ├── Processor.Stack.cs                 - PUSH/POP
│   └── Processor.Step.cs                  - the main switch
└── RamSystem/
    ├── MemoryBus.cs                   # TryRead*/TryWrite*, *UnSafe, TryPeek*, cached Length
    ├── NativeMemoryBuffer.cs          # unsafe, NativeMemory, byte*, ReadUnaligned, CopyTo, finalizer
    └── NativeReadOnlyView.cs          # IReadOnlyNativeBuffer, bounds/Dispose checks, CopyTo
```

Organization notes:
- `Processor` is a `sealed partial` and uses `unsafe struct ArrayRegisters` with `fixed ulong _data[RegTypeExtension.CountInt]` (32 × `ulong` = 256 bytes) instead of a managed array. `ProcessorSnapshot` in `Common` still uses `[InlineArray(RegisterCount)]`.
- `Device` is a `sealed partial`: the logic is split by file; `DeviceCore` owns `Processor` + `MemoryBus` + `byte[] IoMemory` and releases them (`Abort` + `Dispose`). `Device` itself owns the `ManualResetEventSlim _wakeSignal`, caches the `Processor` reference for the hot loops, and keeps `_stepCounter`.
- `NativeMemoryBuffer` is an `unsafe sealed class`; all native code is only here. `MemoryBus` and `NativeReadOnlyView` work through it.
- `MemoryBus.TryPeekInt32LE`/`TryPeekInt64LE` are snapshot/diagnostic reads: they do not change `_lastStatus`/`_faultData` and return a status.
- `Processor.CurrentProcessorSnapshot` is a **property** (not a method) creating a **new** `ProcessorSnapshot` on every access; a read error lands in `FetchStatus`/`DataFault`, not in an exception.

## API

### Overall picture

Public surface by namespace:

| Type | Namespace | Kind | Purpose |
|---|---|---|---|
| `MemoryBus` | `RamSystem` | `class : IDisposable` | Checked `TryReadInt*LE`/`TryWriteInt*LE` (bool + out), `*UnSafe` variants, `TryPeekInt32LE`/`TryPeekInt64LE`, `UpdateAndReadStatus`, `FaultData`, `LastStatus`, `IsDisposed`, `NativeReadOnlyBuffer` |
| `NativeMemoryBuffer` | `RamSystem` | `unsafe sealed class : IDisposable` | `NativeMemory.AllocZeroed`, `ReadUInt*`/`WriteUInt*`, indexer, `Clear`, `LoadProgram`, `CopyTo`, `IsDisposed`, finalizer |
| `NativeReadOnlyView` | `RamSystem` | `class : IReadOnlyNativeBuffer` | `ObjectDisposedException` on `Length` and guarded operations, `ArgumentOutOfRangeException` on indexing/bounds, `CopyTo` overloads |
| `Processor` | `ProcessorSystem` | `sealed partial class` | `Processor(MemoryBus, PortBus, IProcessorPolicy)`, `Step()`, `LaunchProgramm`, `Reset`, `InitHeap`, `Abort()`, `IsAborted`, `EnqueueBiosStatus`/`EnqueueExternalCommand`, `GetDiagnosticData`, `CopyRegisters`, `CurrentProcessorSnapshot` (property) |
| `ProcessorSnapshot` | `Common` | `readonly struct` | Snapshot: `IsRunning`, `IsSleeping`, a copy of 32 registers, `GetRegister(RegType)`, `RawInstruction`, `DataByInstruction`, `FetchStatus`, `DataFault` |
| `ProcessorResult` | `Common` | `readonly record struct` | `Fault`, `Elapsed`, `Steps` - returned by `Device.Run`/`DebugRun` |
| `PortBus` | `PortBusSystem` | `sealed class : IPortBus` | Sector bus: `SectorCount`, `PortsOnDevice`, `TotalPorts`, `IsFreeSector`, `RegisterDevice`, `UnregisterDevice`, `ReadPort`, `WritePort`, `WakeProcessor` |
| `DeviceCore` | `DeviceSystem` | `sealed class : IDisposable` | Shared core: `Processor`, `Ram`, `IoMemory`, `ProcessorPolicy`, `NativeReadOnlyBuffer`, `ReadPort`/`WritePort`, `LoadProgram`/`TryLoadProgram`, `CopyRegisters`, `GetLastFault`, `Stop`, `Dispose`; ODE for guarded members |
| `Device` | `DeviceSystem` | `sealed partial class : IPortController` | `Run`, `DebugRun`, `RunStep`, `Step`, `BatchStep`, `StepDebug`, `BatchStepDebug`, `LoadProgram`, `TryLoadProgram`, `Stop`, `WakeProcessor`, `EnqueueExternalCommand`, `ReadPort`/`WritePort`, `CopyRegisters`, `GetLastFault`, `ClearRegisters`, `ResetMemoryRam`, `IsRunning`, `StepCount`, `MaxRamSize`, `NativeReadOnlyBuffer` |
| `ManagerDevices` | `Managers` | `class : IDisposable` | `TryAddDevice`, `RemoveDevice`, `ChangeSector`, `GetDevice`, `TryGetDevice`, `GetAllDevices`, `Count`, `IsDisposed`, `CreateDevice`, `PortBus` |

### `MemoryBus` - RAM

Checked methods use the `Try` pattern: they return `bool` (`true` on success) and the value via `out`. They **do not throw** for an invalid address; on error they return `false`, set the `out` value to `0`, and store the error in `_lastStatus`/`_faultData` (read via `UpdateAndReadStatus()` / `FaultData`). A successful access does **not** touch the status fields. `*UnSafe` variants have no bounds/alignment checks.

| Method | What it does | Checks |
|---|---|---|
| `TryReadInt8LE(ulong, out byte)` | reads a byte | upper bound only |
| `TryReadInt16LE`/`TryReadInt32LE`/`TryReadInt64LE` | reads an LE value | bound + alignment by 2/4/8 |
| `TryWriteInt8LE`/`TryWriteInt16LE`/`TryWriteInt32LE`/`TryWriteInt64LE` | writes an LE value | the same (8-bit: bound only) |
| `ReadInt8LEUnSafe`/`WriteInt8LEUnSafe`... | no checks | none |
| `TryPeekInt32LE`/`TryPeekInt64LE` | diagnostic reads | alignment + bound, **without** changing `_lastStatus`/`_faultData` |
| `UpdateAndReadStatus()` | returns and resets `_lastStatus` to `Success` | - |
| `LoadProgram(ReadOnlySpan<byte>, ulong)` | copies a program into RAM | `ArgumentOutOfRangeException` when out of bounds; `ObjectDisposedException` after `Dispose` |
| `ClearMemory()` | zeroes the buffer | no-op after `Dispose` |
| `IsDisposed` | state of the underlying native buffer | - |

For aligned sizes the error is `AlignmentFault` only when the range fits (`address <= _length - size`); an out-of-range address is `SegmentationFault` even if it is also unaligned.

**Status race:** `_lastStatus` and `_faultData` are neither `volatile` nor lock-protected. `UpdateAndReadStatus` resets the status - the consumer must call it after a failed checked operation, otherwise the error "sticks"; a successful `Try*` does not clear an old error. `TryPeek*` does not touch the status. The native buffer and cached `_length` are `readonly`: `Length` and `IsDisposed` keep working after `Dispose`, while `TryRead*`/`TryWrite*`/`TryPeek*`/`*UnSafe` dereference the freed native pointer and are UB.

### `NativeMemoryBuffer` - native buffer

The only native-memory `unsafe` class. After `Dispose` all `Read*`/`Write*`/the indexer are **UB**: `_ptrRam` becomes `null`. `LoadProgram` and `CopyTo` throw `ObjectDisposedException`, `Clear` silently does nothing after `Dispose`, `IsDisposed` returns `true` after release. The finalizer frees the memory if `Dispose` was not called.

- `NativeMemory.AllocZeroed(nuint)` - allocates zeroed memory; on failure - `OutOfMemoryException`.
- `ReadUInt16/32/64` / `WriteUInt16/32/64` - `Unsafe.ReadUnaligned<T>`/`WriteUnaligned`, with `BinaryPrimitives.ReverseEndianness` when the platform is not little-endian.
- `this[ulong index]` - `*(_ptrRam + index)`, no checks.
- `LoadProgram(ReadOnlySpan<byte>, ulong)` - checks `IsDisposed` (ODE), returns on an empty span, checks bounds (ArgumentException), then `NativeMemory.Copy`.
- `CopyTo(Span<byte> destination, nuint start, nuint length)` - checks `IsDisposed` (ODE), destination length and source range (ArgumentOutOfRangeException), returns for zero length, then `NativeMemory.Copy`.
- `Clear()` - `NativeMemory.Clear` only when not disposed.
- `Dispose`/`~NativeMemoryBuffer` - `Interlocked.Exchange` on an `int`; repeated calls are safe.

### `NativeReadOnlyView` - read-only view

`IReadOnlyNativeBuffer` from `Contracts`. `Length` checks `IsDisposed` and throws `ObjectDisposedException`; the indexer first checks `index >= Length` (`ArgumentOutOfRangeException`) and then `IsDisposed` (`ObjectDisposedException`), so an out-of-range index after `Dispose` reports the range error. `CopyTo` is forwarded to `NativeMemoryBuffer.CopyTo` (ODE when disposed, range checks). Together with `NativeMemoryBuffer.LoadProgram`/`CopyTo`, these are the guarded entry points after `Dispose` - direct `NativeMemoryBuffer` reads, writes, and indexing remain UB.

`ReadOnlyNativeBufferExtensions` lives outside `Kernel`, in `Nantuc.VmApplication.Extension` (namespace `Nantuc.VmApplication.Extensions.DeviceCtx`). It extends `IReadOnlyNativeBuffer` with `ToArray` overloads, `CopyTo` to `byte[]`/`Memory<byte>`/`Stream`, `TryCopyTo`, typed `Read<T>`, and typed `CopyTo<T>`; its guards and copies go through `Length`/`CopyTo`, so a disposed buffer surfaces `ObjectDisposedException`.

### `Processor` - processor

| Method / property | Purpose |
|---|---|
| `Step()` | processes queues (`CommandFetch`), stops without executing an instruction when aborted, reads the 32-bit word at `rIP`, advances `rIP` by 4, calls the opcode handler |
| `LaunchProgramm(ulong)` | no-op when `IsAborted`; resets `_faultData`/`_isSleeping`/`rFL`/`_stackBase`, sets `rIP`, `rSP` (top of RAM aligned down by 8), `IsRunning = true` |
| `Reset()` | no-op when `IsAborted`; zeroes registers, `_stackBase`, `_faultData`, clears queues and flags (does not clear `_aborted`) |
| `InitHeap(ulong loadAddress, ulong length)` | `rHP = (loadAddress + length).AlignUp(8)` |
| `InitRegHP(ulong)` | sets `rHP` directly |
| `EnqueueBiosStatus(BiosStatus)` | enqueues a status into `_statusFromSimulation`; `_hasSimulationStatus` first, then `_hasCommand` |
| `EnqueueExternalCommand(uint)` | enqueues a raw word into `_externalCommands`; `_hasExternalCommand` first, then `_hasCommand` |
| `GetDiagnosticData()` | a `ProcessorFault` snapshot |
| `CopyRegisters(Span<ulong>)` | copies 32 registers; throws `ArgumentException` if the buffer is < 32 |
| `CurrentProcessorSnapshot` (property) | a **new** `ProcessorSnapshot` on every access: register copy, `IsRunning`, `IsSleeping`, `RawInstruction`, `DataByInstruction`/`FetchStatus` |
| `Abort()` | sets `_aborted` (`Volatile.Write`); irreversible: `Step` stops and sets `IsRunning = false`, `LaunchProgramm`/`Reset` become no-ops |
| `IsRunning`/`IsSleeping`/`IsAborted` | flags read with `Volatile.Read` |

Constructor: `Processor(MemoryBus ram, PortBus portBus, IProcessorPolicy processorPolicy)`. Since 0.32.0 the processor is coupled to the concrete `PortBus` (not `IPortBus`), so a custom `IPortBus` implementation cannot be injected into `Processor`; `PortBus` is the only supported bus.

Registers are `unsafe struct ArrayRegisters` with `fixed ulong _data[RegTypeExtension.CountInt]` (32 × 8 bytes = 256 bytes per instance), indexed by `RegType`. `rFL` is a bit field: bit 0 = Zero, bit 1 = Negative, bit 2 = Carry, bit 3 = Overflow; updated **only** by `CMP`/`TEST`.

`Step()` is a `switch` expression over all 47 opcodes, with `[MethodImpl(AggressiveOptimization)]`. An `Instruction*` handler returns a `BiosStatus`; on `!= Success` it fills `_faultData` (with `ipBefore` - the faulting instruction address), clears `_lastFaultData`, calls `_processorPolicy.ShouldContinue` and `Volatile.Write(_isRunning, ...)`.

**Instruction fetch:** `Step` reads the word through checked `_ram.TryReadInt32LE(ip, out rawInst)`, so `rIP` must be 4-byte aligned and `ip + 4 <= Length`; otherwise `AlignmentFault`/`SegmentationFault` (`FaultData` = the address) is returned and the policy decides whether to continue. Targets of `JMP`/`JZ`/`JNZ`/`JG`/`JL`/`JA`/`JB`/`CALL` are validated only against `target < Length`; target alignment is the program's responsibility.

**64-bit immediate operand:** `Get64IntData(out ulong data)` reads `rIP`, aligns it up to 8, reads a `ulong` through checked `_ram.TryReadInt64LE`, then **assigns `rIP = aligned_ip + 8`** (only on success). On error `rIP` stays after the 4-byte word, and `FaultData` = the immediate address.

### `ProcessorSnapshot` - state snapshot

Created by the **property** `Processor.CurrentProcessorSnapshot`. Contains `IsRunning`, `IsSleeping`, a copy of 32 registers, and `GetRegister(RegType)` (returns `0` for an out-of-range value). `RawInstruction`/`DataByInstruction` are the word at `rIP` and the immediate (if the opcode needs one), `FetchStatus` is the fetch status, `DataFault` is the faulting address (0 on success). The snapshot does not throw: an unknown opcode or an out-of-bounds access is reflected in `FetchStatus`/`DataFault`.

### `PortBus` - sector port bus

- The address is split into a "sector" (`address >> DeviceShift`) and an "offset" (`address & OffsetMask`).
- `RegisterDevice(IPortUse, uint)` - `IPortUse`, not `IPortController`; `ArgumentNullException` on `null`, `false` - sector busy/out of range.
- `ReadPort` returns `ReadPortResult(Data, Status)`; `Status = NullDeviceInput` if there is no device at the address.
- `WritePort` returns a `BiosStatus`: `Success` or `NullDeviceOutput`.
- `WakeProcessor` - `bool`; wakes the device at **any** address in its sector (the offset is ignored).
- `RegisterDevice`/`UnregisterDevice` manipulate the `_devices` array directly; **there is no thread safety** (see the type `<remarks>`).

### `DeviceCore` - shared device core

`public sealed class DeviceCore : IDisposable` (namespace `DeviceSystem`) owns the `MemoryBus`, the `Processor`, and the `byte[] IoMemory` array (length `portBus.PortsOnDevice`). Constructor: `DeviceCore(PortBus portBus, RamSize size, IProcessorPolicy processorFaultPolicy)`. It exposes `Processor`, `Ram`, `IoMemory`, `ProcessorPolicy`, `NativeReadOnlyBuffer`, `IsRunning`, `MaxRamSize`, `IsDisposed`, `ReadPort`, `WritePort`, `WakeProcessor`, `EnqueueExternalCommand`, `Stop`, `GetLastFault`, `CopyRegisters`, `ClearRegisters`, `LoadProgram`, `TryLoadProgram`, `ResetMemoryRam`, `ThrowIfDisposed`, and `Dispose`. It does not implement `IPortController` and has no `Run`/`Step` loops; `Device` (blocking) and `AsyncDevice` (in `Nantuc.VmApplication.Extension`) are built on it.

`DeviceCore.Dispose()` is idempotent through `Interlocked.Exchange`: it calls `Processor.Abort()` and then `Ram.Dispose()`. Guarded members (`Stop`, `EnqueueExternalCommand`, `GetLastFault`, `CopyRegisters`, `ClearRegisters`, `LoadProgram`, `TryLoadProgram`, `ResetMemoryRam`) call `ThrowIfDisposed()` and throw `ObjectDisposedException` after disposal. `ReadPort`/`WritePort` remain bounds-checked without throwing (out-of-range gives `0`/is ignored); `WakeProcessor`, `IsRunning`, `MaxRamSize`, `NativeReadOnlyBuffer`, and `IsDisposed` do not call `ThrowIfDisposed()`.

### `Device` - computing device

`Device` is a `sealed partial class : IPortController` that wraps a `DeviceCore` (RAM + processor + I/O byte array), owns the `ManualResetEventSlim _wakeSignal`, caches `_processor` for the hot loops, and keeps `_stepCounter`. It implements `IPortController`, so it can be registered on `PortBus` via `ManagerDevices.TryAddDevice`.

| Method | Purpose |
|---|---|
| `Run(ulong startIndex, long? stepLimit, bool showTimer)` | returns `ProcessorResult`; blocking run until completion/failure; `stepLimit` - step limit -> `InfinityLoop`; a negative limit is `ArgumentOutOfRangeException` **before** `GlobalInit`; `Elapsed` is measured only when `showTimer` is true (otherwise `TimeSpan.Zero`); `Steps` is the final `StepCount` |
| `DebugRun(ulong start, long stepLimit, int delay, Action<ProcessorSnapshot>? onStep)` | returns `ProcessorResult`; run with a delay (ms; `0` - no sleep) and a per-step callback (before the step); negative `stepLimit`/`delay` throw before `GlobalInit`; `Elapsed` is always `TimeSpan.Zero` |
| `RunStep(ulong? start)` | initialization without starting the loop; `start ?? 0` - if `null`, `rIP` is set to `0` (the end of RAM is only used for `rSP` in `LaunchProgramm`); sets `IsRunning = true` |
| `StepDebug(Action<ProcessorSnapshot>? OnStep)` / `BatchStepDebug(int count, Action<ProcessorSnapshot>? OnStep)` | manual steps; the callback receives `Processor.CurrentProcessorSnapshot` **before** the step; no-op when the processor is not running |
| `Step()` / `BatchStep(int)` | manual steps; `BatchStep` with a negative `count` throws; `StepCount` grows only while the processor is running and not sleeping |
| `LoadProgram(ReadOnlySpan<byte>, ulong)` / `TryLoadProgram` | load + `Processor.InitHeap` (`rHP = (loadAddress + programLength).AlignUp(8)`); `LoadProgram` throws `InvalidOperationException` when out of bounds, `TryLoadProgram` returns `false`; both throw `ObjectDisposedException` after `Dispose` |
| `Stop()` / `WakeProcessor()` / `EnqueueExternalCommand(uint)` | from another thread: `Enqueue*` + `_wakeSignal.Set()` |
| `CopyRegisters` / `GetLastFault` / `ResetMemoryRam` / `ClearRegisters` | snapshots/reset (guarded by `DeviceCore`: throw `ObjectDisposedException` after `Dispose`) |
| `ReadPort` / `WritePort` | bounds-checked without exceptions - return `0`/ignore when outside `DeviceCore.IoMemory.Length` |
| `IsRunning` / `StepCount` / `MaxRamSize` / `NativeReadOnlyBuffer` | state and direct RAM view |
| `Dispose()` / `~Device()` | calls `DeviceCore.Dispose()` (`Abort` + RAM dispose), then sets and disposes `_wakeSignal`; sequential repeated `Dispose` is safe because `DeviceCore.IsDisposed` is checked, but the check is not atomic (see What to fix) |

`Stop`/`WakeProcessor`/`EnqueueExternalCommand` are the only methods that are safe from another thread (they use `Enqueue*` + `_wakeSignal.Set()`). `Run`/`DebugRun`/`Step`/`BatchStep`/`Dispose` are not: releasing RAM while the loop runs is a use-after-free.

`StepCount` is read with `Volatile.Read`. `Step()` writes `_stepCounter + 1` with `Volatile.Write` on every running non-sleeping step. `Run` and `RunSimulationLoopWithLimit` do not call the public `Step()`: they keep `localSteps`, flush `_stepCounter` when `(localSteps & 0xFFF) == 0` (every 4096 non-sleeping steps), before a sleep wait, and at loop end. `DebugRun` calls `Step()` each iteration and therefore updates the counter every step. The returned `Steps` and the final `StepCount` are exact after a run, but polling `StepCount` from another thread during `Run` can observe a stale value for up to 4096 steps.

### `ManagerDevices` - registry

- `CreateDevice(RamSize, IProcessorPolicy)` - a new `Device` (not registered).
- `TryAddDevice` - `IdState.Valid` on success; otherwise `NotAssigned` (registry full), `SectorBusy` (sector busy), `NoFreeSlot` (no slot and no ID), `Rejected` (`PortBus.RegisterDevice` returned `false`). `out int id` receives `-1`/`-2`/`-3`/`-4`. **The registry does not dispose `device` on failure** (since 0.42.0): the caller owns it and must dispose it. `null` - `ArgumentNullException`; an already disposed registry throws `ObjectDisposedException` (and also does not dispose `device`). On `Valid` the registry takes ownership: `RemoveDevice` and `Dispose` dispose the controller.
- Slots (`DeviceEntry`) are reused: `IsFreed = true` keeps the `Id`, so a re-registered device keeps its id.
- `Count` - a live counter (`_liveCount`) incremented on `TryAddDevice` and decremented on `RemoveDevice`; there is no O(n) recount.
- `GetAllDevices` - a new `DeviceInfo` list sorted by `Id` (allocates and sorts on every call).
- `GetDevice(int)` / `TryGetDevice<T>(int, out T?)` - by `Id`; `TryGetDevice` requires `where T : class, IPortController`.
- `RemoveDevice`/`ChangeSector` - unregister/re-register on `PortBus`; `ChangeSector` rejects another occupied sector or an out-of-range sector and leaves the device untouched.
- `Dispose` unregisters all devices from `PortBus`, disposes controllers, clears the dictionary and resets `_nextId`; it is idempotent through `Interlocked.Exchange(ref _disposed, 1)`. It does not synchronize with `TryAddDevice` (see What to fix).
- `IsDisposed` (`Volatile.Read` of `_disposed`) reports the state without throwing; all other public members after `Dispose` throw `ObjectDisposedException`.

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

ProcessorResult result = device.Run(
    startIndex: 0,
    stepLimit: 10_000,
    showTimer: true);

ProcessorFault fault = result.Fault;
Console.WriteLine($"{fault.Status} @ 0x{fault.InstructionPointer:X}; steps={result.Steps}, elapsed={result.Elapsed}");
```

**Step-by-step execution in debug mode:**

```csharp
device.RunStep(start: 0);

device.StepDebug(step => Console.WriteLine($"IP=0x{step.GetRegister(RegType.rIP):X}"));
device.BatchStepDebug(3, OnStep: null);
```

**Quick step-by-step execution:**

```csharp
device.RunStep(start: 0);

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

var myDevice = new MyDevice();
IdState state = manager.TryAddDevice(myDevice, "my-dev", sector: 0, out int id);
if (state != IdState.Valid)
{
    Console.Error.WriteLine($"register failed: {state} (id={id})");
    myDevice.Dispose(); // rejected devices stay owned by the caller
}
```

**Direct RAM read:**

```csharp
IReadOnlyNativeBuffer ram = device.NativeReadOnlyBuffer;
nuint n = (nuint)Math.Min((ulong)ram.Length, 64UL);
for (nuint i = 0; i < n; i++)
    Console.Write($"{ram[i]:X2} ");

byte[] dump64 = new byte[64];
ram.CopyTo(dump64); // IReadOnlyNativeBuffer.CopyTo(Span<byte>)

// !! after device.Dispose() both Length and indexing throw ObjectDisposedException
```

**Checked read through MemoryBus (inside your own handler):**

```csharp
ulong addr = 0x10;
if (!memoryBus.TryReadInt32LE(addr, out uint value))
{
    BiosStatus st = memoryBus.UpdateAndReadStatus();
    Console.Error.WriteLine($"{st} @ 0x{memoryBus.FaultData:X}");
}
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
- After a failed checked `MemoryBus` operation (`TryRead*`/`TryWrite*` returned `false`) call `UpdateAndReadStatus()`; it returns and resets the status. A successful `Try*` does not touch it.
- Use `TryPeek*` for diagnostics - it does not reset the status and does not spoil `FaultData`.
- Remember that `ReadPort`/`WritePort` in `Device` **do not throw** - out-of-range gives `0`/ignore, not an exception.
- Call `Stop`/`WakeProcessor`/`EnqueueExternalCommand` from another thread, and `Run`/`Step`/`BatchStep`/`Dispose` only from a single coordinator thread.
- A previously saved `IReadOnlyNativeBuffer` (or `device.NativeReadOnlyBuffer`) remains a valid reference after `device.Dispose()`, but its guarded operations (`Length`, indexer, `CopyTo`) throw `ObjectDisposedException` - not UB. The property itself no longer fails with NRE.
- Dispose a device yourself if `ManagerDevices.TryAddDevice` rejects it - the registry takes ownership only on `IdState.Valid`.
- After `Processor.Abort()`, treat the processor as permanently stopped: `Step` does not execute instructions and `LaunchProgramm`/`Reset` are no-ops.
- `Processor.CurrentProcessorSnapshot` (property) returns a new `ProcessorSnapshot`; it can be saved and used after the next step.

**Don't:**
- Rely on `_lastStatus` between operations without `UpdateAndReadStatus` - the status "sticks".
- Read/write `_ioMemory`/`NativeMemoryBuffer` directly from another thread while `Run` is active.
- Register/unregister devices (`RegisterDevice`/`UnregisterDevice`/`ChangeSector`) while `Device.Run` is active - there is no synchronization.
- Use `NativeMemoryBuffer` directly after `Dispose` - UB, not an exception (only `LoadProgram` and `NativeReadOnlyView` are protected).
- Keep an `IReadOnlyNativeBuffer` obtained from `Device.NativeReadOnlyBuffer` after `Dispose()` of the device - `ObjectDisposedException` on the next indexing.
- Poll `Device.StepCount` from another thread while `Run` is active expecting an exact value - it is flushed only every 4096 non-sleeping steps (use the returned `ProcessorResult.Steps` after the run).
- Expect `GetDiagnosticData()` to be reset by `Processor.Reset()`: `Reset()` **does** reset `_faultData`, but `GetLastFault()` after `Stop()` may return `HostStopped`.

## Special information

### WAsm / cross-platform

| Aspect | Status | Comment |
|---|---|---|
| WAsm build | !!️ | Builds for `browser-wasm` without csproj changes, but `Device.Run`/`DebugRun` are synchronous blocking methods. On single-threaded WAsm they block the UI thread. Requires a Web Worker or an async loop. |
| `NativeMemory` | !!️ | `NativeMemory.AllocZeroed`/`Free`/`Clear` work on WAsm (emscripten linear memory). But a 2 GiB allocation (`RamSize.GB2`) in a browser will almost certainly throw `OutOfMemoryException` - the WAsm linear-memory limit is ~4 GiB for the whole process, with fragmentation. `MemoryBus`/`Device` do not check this limit. |
| `unsafe` / `byte*` | - | `NativeMemoryBuffer` is `unsafe`; WAsm supports pointers. `Unsafe.ReadUnaligned`/`WriteUnaligned` work. |
| `stackalloc` / `InlineArray` | - | `stackalloc` is used in `Processor.CurrentProcessorSnapshot` (32 × 8 bytes per access). Processor registers are `fixed ulong[32]` in `unsafe struct ArrayRegisters`; `[InlineArray(32)]` is used by `ProcessorSnapshot` in `Common`. Both are compile-time, AOT-friendly. |
| `Interlocked` / `Volatile` | !!️ | `Interlocked.Exchange` in `NativeMemoryBuffer.Dispose`, `DeviceCore.Dispose`, `ManagerDevices.Dispose`; `Volatile.Read/Write` in `Processor`, `Device`, `DeviceCore`, `ManagerDevices`, `NativeMemoryBuffer` - on single-threaded WAsm these are no-ops, but the code works. With threaded WAsm - atomic. |
| `ConcurrentQueue<T>` | - | Two queues in `Processor` (`_externalCommands`, `_statusFromSimulation`). On single-threaded WAsm - just a queue; with threads - lock-free. |
| `ManualResetEventSlim.Wait(...)` | !!️!!️ | In `Device.ProcessorSleepWait` - `_wakeSignal.Wait(_processorPolicy.SleepWaitTimeout)` (15 ms) blocks the current thread when `IsSleeping`, then `Reset()`. In a browser - UI block; on multithreaded WAsm/ARM - a signal-loss window. |
| `Thread.Sleep(delay)` | !!️!!️ | `RunSimulationLoopDebug` - `Thread.Sleep(delay)`. In a browser - UI block. |
| `Stopwatch` | - | `Run` with `showTimer: true` uses `Stopwatch.GetTimestamp()`/`GetElapsedTime`; `DebugRun` always returns `TimeSpan.Zero`; works on WAsm. |
| `IFileService` | n/a | There is no such interface in this set of files. |
| `Regex` / trimming | - | No Regex; no reflection, `Type.GetType`, `Activator.CreateInstance`, `dynamic`. Trimming-friendly. |
| AOT | - | No `Expression.Compile`, `MakeGenericMethod`/`MakeGenericType`. The opcode `switch` in `Step` is AOT-friendly. The only generic code is `TryGetDevice<T>`. |

**Bottom line:** the code builds for WAsm and AOT, but the **synchronous blocking execution model** (`Run`, `Thread.Sleep`, `ManualResetEventSlim.Wait`) is unsuitable for browser-WAsm in single-threaded mode. `NativeMemory.AllocZeroed` works, but large `RamSize` values (≥ `MB512`–`GB1`) risk `OutOfMemoryException`. For browser production - Web Worker + async loop + RAM ≤ ~256 MiB.

### `Processor.Step` - processing order

1. `CommandFetch()`: `Volatile.Read(ref _hasCommand)` - if `true`, **first** `Volatile.Write(ref _hasCommand, false)`, then `ProcessExternalCommandsSlow`/`ProcessSimulationStatusSlow`.
2. If `!Volatile.Read(ref _isRunning) | Volatile.Read(ref _isSleeping)` - exit (`|`, not `||`).
3. If `Volatile.Read(ref _aborted)` - `IsRunning = false` and exit (no instruction is fetched or executed).
4. `ip = rIP`; `ipBefore = ip`; if `!_ram.TryReadInt32LE(ip, out rawInst)` - `dat = RecordFaultContext(_ram.UpdateAndReadStatus(), _ram.FaultData)`; otherwise `opCode = GetOpCode(rawInst)`, `rIP += 4`, `switch` on the opcode -> `BiosStatus`.
5. If `dat != Success` - `_faultData = new(dat, _lastFaultData, ipBefore, opCode)`, `_lastFaultData = 0`, `Volatile.Write(ref _isRunning, !IsTerminal(dat) && _processorPolicy.ShouldContinue(_faultData))`.

`ProcessExternalCommandsSlow` clears `_hasExternalCommand` **before** draining the queue and re-sets the flag if the queue is still non-empty; `ProcessSimulationStatusSlow` does the same for `_hasSimulationStatus`. `ExecuteExternalCommand` understands only `END`/`HALT`/`WAKE` and silently ignores other commands.

### `rFL` flags and branches

`ZeroFlagSet` - `(rFL & 1) != 0`; `NegativeFlagSet` - `(rFL & 2) != 0`; `CarryFlagSet` - `(rFL & 4) != 0`; `OverflowFlagSet` - `(rFL & 8) != 0`. `CMP` sets Z/N/C (borrow `v1 < v2`)/OF (`((v1 ^ v2) & (v1 ^ res)) >> 63`); `TEST` sets only Z/N and clears C/OF. `JG` - `!Z & (N == OF)`, `JL` - `N != OF`; `JZ`/`JNZ` - `Z`/`!Z`; `JA` - `!C & !Z`, `JB` - `C`. `rFL` is reset to `0` in `LaunchProgramm`.

### Stack and heap

`rSP` is initialized in `LaunchProgramm` as `_ram.Length.AlignDown(8UL)`; `rHP` - in `Processor.InitHeap` as `(loadAddress + programLength).AlignUp(8)` (called from `Device.LoadProgram`/`DeviceCore.LoadProgram`). `PUSH`/`CALL` check `rSP < 8`, decrease by 8 and check the collision `rHP >= sp` **before** the write; `POP`/`RET` increase by 8. `RET` checks `sp >= _stackBase` (empty stack -> `StackUnderflow`) and `returnAddress < Length`. `_stackBase` is reset in `Processor.Reset` (which is a no-op after `Abort`).

### Thread safety

- `Processor.Step`/`LaunchProgramm`/`Reset`/`InitHeap` are not thread-safe. `Abort()` writes `_aborted` with `Volatile.Write`; `IsAborted`/`IsRunning`/`IsSleeping` use `Volatile.Read`. Abort is irreversible and `LaunchProgramm`/`Reset` become no-ops after it.
- `EnqueueBiosStatus`/`EnqueueExternalCommand` are safe from another thread (queue + `Volatile.Write`); the flag write order is fixed, but `Reset` can lose a command that arrives during the drain.
- `Device.Stop`/`WakeProcessor`/`EnqueueExternalCommand` are safe (they delegate to `Processor` + `_wakeSignal.Set()`). After `Dispose`, `Stop` and `EnqueueExternalCommand` throw `ObjectDisposedException` via `DeviceCore`; `WakeProcessor` has no explicit `Dispose` guard.
- `PortBus.RegisterDevice`/`UnregisterDevice` are not thread-safe.
- `ManagerDevices` is not thread-safe, except for the idempotent `Dispose` (`Interlocked.Exchange`) and `IsDisposed` (`Volatile.Read`); `TryAddDevice` can still race with `Dispose` (see What to fix).
- `MemoryBus` is not thread-safe (`_lastStatus`/`_faultData` without synchronization); `TryPeek*` too.
- `NativeMemoryBuffer.Dispose` uses `Interlocked.Exchange` and is repeatable; `Read*`/`Write*`/the indexer after `Dispose` are UB.
- `Processor.CurrentProcessorSnapshot` is not thread-safe (it reads registers without synchronization with `Step`); `_faultData` is also read without `Volatile`.
- `DeviceCore.Dispose` is idempotent via `Interlocked.Exchange`; `Device.Dispose` additionally sets/disposes `_wakeSignal` after a non-atomic `_core.IsDisposed` check, so concurrent `Device.Dispose` calls are not synchronized.

### Platform limits

- Target framework: `net10.0`; `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`.
- `unsafe` - in `NativeMemoryBuffer` and in `Processor.ArrayRegisters` (`fixed ulong[32]`); `MemoryBus`/`PortBus`/`Device`/`DeviceCore` are managed.
- `[MethodImpl(AggressiveInlining)]`/`[AggressiveOptimization]` - JIT-oriented; the AOT/WAsm inliner behaves differently.
- `Nullable=enable`, `ImplicitUsings=enable`.

### What this module does not do

- Does not implement `IFileService` - it only works with RAM and ports.
- Does not expose an async API in `Kernel` - `Run`, `Step`, `BatchStep` are synchronous; `AsyncDevice` lives in `Nantuc.VmApplication.Extension`.
- Does not manage the process lifecycle - that is `VmApplication`.
- Does not parse `.bin`/`.nanas` bytecode - it only executes 32-bit words via `Processor.Step`.

## What to fix

### Correctness and dangerous spots

1. **`Device.Dispose` does not wait for the loop to stop.** `DeviceCore.Dispose()` calls `Processor.Abort()` and immediately `Ram.Dispose()`; `Device.Dispose()` then sets and disposes `_wakeSignal`. If `Run`/`DebugRun` is executing on another thread, `Abort` is observed only at the start of the next `Step`, while the current step/loop can still touch RAM (use-after-free) and the loop may wait on a disposed `_wakeSignal` (`ProcessorSleepWait`). `Device.Dispose` also checks `_core.IsDisposed` without synchronization, so concurrent `Dispose` calls can both touch `_wakeSignal`. Needs an explicit "dispose only after stop" contract or a wait for `IsRunning == false` with a timeout.

2. **`Processor.Step`: a policy can spin on fetch faults.** If `IProcessorPolicy.ShouldContinue` returns `true` for a fetch `SegmentationFault`/`AlignmentFault`, `rIP` does not advance - `Run` without a `stepLimit` loops on the same address. Fetch errors should be terminal (or counted by the limit).

3. **`Device`/`DeviceCore` after `Dispose`.** `DeviceCore`'s guarded members (`LoadProgram`, `TryLoadProgram`, `ResetMemoryRam`, `Stop`, `EnqueueExternalCommand`, `GetLastFault`, `CopyRegisters`, `ClearRegisters`) throw `ObjectDisposedException`; `Device.Run`/`DebugRun`/`RunStep` reach `ThrowIfDisposed` through `GlobalInit`. Other `Device` members (`Step`, `BatchStep`, `StepDebug`, `BatchStepDebug`, `ReadPort`, `WritePort`, properties, `WakeProcessor`) do not check disposal. After `Abort` the processor reports `IsRunning == false` only after the next `Step`, so `StepDebug` can still take a snapshot of freed RAM. Needs one contract for all entry points.

4. **`MemoryBus` after `Dispose` is only partly guarded.** `_memory` and `_length` are `readonly`, so `Length`/`IsDisposed`/`NativeReadOnlyBuffer` no longer NRE. But `TryRead*`/`TryWrite*`/`TryPeek*`/`*UnSafe` do not call `ThrowIfDisposed` and dereference the freed native pointer (UB/AccessViolation); `LoadProgram` throws ODE and `ClearMemory` silently no-ops. Needs `ObjectDisposedException` in all public entry points or explicit UB documentation.

5. **`NativeMemoryBuffer`: inconsistent `Dispose` contract.** `LoadProgram`/`CopyTo` throw ODE, `Clear` silently skips, the indexer/`Read*`/`Write*` are UB. `IsDisposed` and the finalizer are correct. Needs one contract.

6. **`Processor.Reset` can lose commands in a race.** Queues are drained with `TryDequeue` loops and then the flags are cleared without `Volatile`: an `Enqueue*` between the drain and the clear loses the command. Needs a lock or a documented single-thread restriction.

7. **Mixed memory model in `Processor`.** `IsRunning`/`IsSleeping`/`IsAborted` now use `Volatile.Read`, but writes in `LaunchProgramm`/`Reset`/`ExecuteExternalCommand` remain plain; `_faultData`/`_hasCommand` are also written without barriers. Works on x86, no guarantees on ARM/threaded WAsm.

8. **`LaunchProgramm` does not clear the queues** (unlike `Device.GlobalInit`, which calls `Reset`); a public `Processor.LaunchProgramm` after `HALT`/`Stop` keeps old commands/statuses.

9. **`Device.ProcessorSleepWait`: signal-loss window.** `Wait(timeout)` + `Reset()`: a `Set()` from `Stop`/`WakeProcessor` between the `Wait` return and `Reset` is lost (up to 15 ms). Needs a `Wait` loop on `IsSleeping` or an auto-reset event.

10. **`Device` does not check `Dispose`** in `Step`/`BatchStep`/`StepDebug`/`BatchStepDebug`/`ReadPort`/`WritePort`/`WakeProcessor` and in the state properties; `DeviceCore` also lacks guards on `ReadPort`/`WritePort`/`WakeProcessor` and its properties. After `Dispose`, `StepDebug`/`BatchStepDebug` may still take a snapshot of freed RAM while `IsRunning` is still true.

11. **`RunStep` sets `IsRunning = true`**, so a later `Run` throws `ThrowIfRun`. This should be documented (or `RunStep` should not count as a run).

12. **`onStep` is invoked before the step.** `StepDebug`/`BatchStepDebug`/`RunSimulationLoopDebug` take the snapshot before `Step()`, although the name suggests a post-step callback (the current XML on `Device.StepDebug`/`BatchStepDebug` is missing); `RunSimulationLoopDebug` also snapshots before the limit check (no callback after the last step, but an extra one before the first). Fix the contract.

13. **`Device.GetLastFault` after `Stop`** may return `HostStopped`: `Stop` enqueues the status and the next `Step` processes it even if the program has already finished.

14. **`ExecuteExternalCommand` silently ignores unknown opcodes** - no fault, no diagnostics.

15. **`ProcessSimulationStatusSlow` writes `OpCode = 0`** (`NOP`) into `ProcessorFault`, losing the real opcode; `FaultData` for such statuses is `_lastFaultData` (usually 0).

### API and contracts

16. **`ManagerDevices.TryAddDevice`: stale/incomplete XML** - `<param name="device">` still claims that on any `IdState` failure the device always cleans up resources, and the `<exception>` text says a disposed registry disposes the passed device. Since 0.42.0 the code does neither: the caller owns a rejected device and must dispose it, and a disposed registry only throws `ObjectDisposedException`. There are no `<param>` tags for `name`/`sector`/`id` and no `<returns>`. Fix the XML or restore the behavior.

17. **`ManagerDevices.Dispose` is claimed to be concurrently idempotent**, but only `Dispose` itself uses `Interlocked.Exchange`; `TryAddDevice` checks `_disposed` and adds the device without any lock: a device can be added to an already-cleared dictionary and never disposed. The check and the add must be synchronized.

18. **`ManagerDevices.FindFreeSlot` is a linear scan** over the dictionary; with many devices a free-slot queue is better.

19. **`PortBus` allows the same `IPortUse` in several sectors**; `UnregisterDevice` does not check ownership. This is convenient for `ChangeSector`, but the contract is undocumented.

20. **`Processor` requires the concrete `PortBus`** instead of `IPortBus` (breaking change in 0.32.0). This removes the ability to inject a custom `IPortBus` into `Processor` and makes the processor harder to test in isolation; keep the constructor on the interface unless `PortBus`-specific members become necessary.

21. **`Device.LoadProgram` throws `InvalidOperationException` for an out-of-range address**, while `MemoryBus.LoadProgram` throws `ArgumentOutOfRangeException` for the same condition. Unify the exception type (or document both contracts).

22. **`Processor.InitHeap` does not check `loadAddress + length <= Length`** - a public call can set `rHP` beyond RAM.

### Documentation

23. **XML documentation is incomplete:** `Processor.Step`, `LaunchProgramm`, `Reset`, `InitHeap`, `Enqueue*`, `CopyRegisters`, `GetDiagnosticData`, `InitRegHP`, `Abort`, `IsAborted`, `IsRunning`, `IsSleeping`, `CurrentProcessorSnapshot`; `Device` (`IsRunning`, `StepCount`, `MaxRamSize`, `NativeReadOnlyBuffer`, `Step`, `BatchStep`, `RunStep`, `StepDebug`, `BatchStepDebug`, `Dispose`); most of `DeviceCore`; `ManagerDevices` (ctor, `TryAddDevice`); `MemoryBus.TryPeekInt64LE`, `LastStatus`, `IsDisposed`; `NativeMemoryBuffer.CopyTo`. Enable `GenerateDocumentationFile` + `CS1591`.

24. **`Nantuc.Kernel.csproj`:** `<TargetFrameworks>` with a single TFM; no `GenerateDocumentationFile`/`WarningsAsErrors` for CS1570/CS1572/CS1573/CS1574 - XML drift is not caught by the build.

### Tests and performance

25. **Kernel tests now live in `tests/Nantuc.VmApplication.Tests/Kernel`** (`ProcessorTests`, `MemoryBusTests`, `PortBusTests`, `ManagerDevicesTests`, `DeviceTests`), plus `NanasmEncoderCompatibilityTests`, which checks byte-for-byte parity between `ProgramBuilder` and the textual nanasm assembler. They cover instruction execution, flags/branches, stack/`CALL`/`RET`, faults, snapshots, checked RAM access, sector math, ids/slot reuse, and dispose contracts. Still uncovered: `NativeMemoryBuffer` finalizer, `Processor.Reset`/`Abort`/`Dispose` races, `DeviceCore`, `ProcessorResult`/`StepCount` batching, and WAsm/AOT behavior.

26. **`Processor.Step` remains the largest dispatch** (cyclomatic 53, MI 27.8 per `docs/Metrics/METRICS-Nantuc.Kernel.md`); `InstructionBodyLOAD`/`InstructionBodySTORE` are the next hot spots (cognitive 9 each). `CommandFetch` is extracted, but the dispatch is still large; watch the metric and coverage.

27. **`ManagerDevices.GetAllDevices`** sorts and allocates a list on every call - for frequent polling a cache/`IReadOnlyList` is needed.

28. **`Device.StepCount` is a plain `long` read via `Volatile.Read`**, while `Step()` writes `Volatile.Write(_stepCounter + 1)` (not atomic). `Run`/`RunSimulationLoop*` cache `localSteps` and flush every 4096 non-sleeping steps, on sleep and at loop end, so polling during `Run` can be stale. It is a monotonic counter for a single coordinator thread, not a thread-safe metric; do not use it for cross-thread synchronization.
