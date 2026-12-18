# Nantuc.Contracts - README

> Nantuc platform contracts: interfaces for the port bus, processor, fault policies, and optimizations.  
> The only layer that `Kernel`, `VmApplication`, and `Extensions` all depend on.  
> [← Root](../README.md), [Common](../../src/Nantuc.Common/README.md), [Kernel](../../src/Nantuc.Kernel/README.md)

## Table of contents
- [About this module](#about-this-module)
- [Local project tree](#local-project-tree)
- [API](#api)
- [API examples](#api-examples)
- [How close the module is to the user](#how-close-the-module-is-to-the-user)
- [Special information](#special-information)

## About this module

`Nantuc.Contracts` is the platform's abstraction layer. There is no processor logic, no buses, no devices, no state here: only `interface`s, `readonly record struct`s for results, and one `readonly struct` with validation (`OptimizationId`). Everything the kernel user should be able to call is declared here; the implementation lives in `Kernel`/`VmApplication`/`Extensions`.

The module depends only on `Nantuc.Common` (for `BiosStatus` and `ProcessorFault`). `Kernel` depends on `Contracts`, `VmApplication` - on `Kernel`, `Extensions` - on `Contracts`/`Common`. `Contracts` is the single point where these three layers converge without circular references.

Key roles of the module:
- Port bus: `IPortBus`, `IPortUse`, `IPortController`, `ReadPortResult`.
- Processor: `IProcessorPolicy` (with a cached `Default`).
- Optimizations: `OptimizationId`, `OptimizationLogEntry`, `IReadOnlyLogOptimization`.
- Devices: `DeviceInfo`, `IReadOnlyNativeBuffer`.
- Measurement results: there are none in `Contracts` - since 0.36 a run returns `Nantuc.Common.ProcessorResult(ProcessorFault Fault, TimeSpan Elapsed, long Steps)`; `TimeSimulationResult` was removed.

The project is a leaf in terms of dependencies (only `Common`) and contains no `unsafe`, `NativeMemory`, `Regex`, or reflection.

## Local project tree

All types live in the namespace `Nantuc.Contracts`, the structure is flat:

```
Nantuc.Contracts/
├── Nantuc.Contracts.csproj           # net10.0, ProjectReference: Common
├── DeviceInfo.cs                     # readonly record struct DeviceInfo
├── IReadOnlyNativeBuffer.cs          # interface IReadOnlyNativeBuffer (Length, indexer, CopyTo overloads)
├── IPortBus.cs                       # interface IPortBus
├── IPortController.cs                # interface IPortController : IPortUse, IDisposable
├── IPortUse.cs                       # interface IPortUse
├── IProcessorPolicy.cs               # interface IProcessorPolicy + nested DefaultProcessorPolicy
├── IReadOnlyLogOptimization.cs       # interface IReadOnlyLogOptimization
├── OptimizationId.cs                 # readonly struct OptimizationId
├── OptimizationLogEntry.cs           # readonly record struct OptimizationLogEntry
└── ReadPortResult.cs                 # readonly record struct ReadPortResult
```

Organization notes:
- Files `OptimizationId.cs` and `OptimizationLogEntry.cs` - the file name matches the type name (previously there was `TypeOptimization.cs` with the type `OptimizationId` - now renamed).
- `IPortController.cs` - one-liner, but with `///`, `<see>` references to `IPortUse`/`IDisposable`, and `<remarks>` stating that dispose is called by the bus owner and the device must not be used after dispose.
- `IProcessorPolicy` contains a nested `private class DefaultProcessorPolicy : IProcessorPolicy`. It implements only `ShouldContinue` and inherits the default interface members (`SleepWaitTimeout`, `AllowUnsafeOpCodes`). This is non-standard for contracts, but deliberate: the "default policy" is part of the contract.

## API

### Overall picture

The module has 7 `interface`s and 4 `struct`/`record struct`s. Public surface:

| Type | Kind | Purpose |
|---|---|---|
| `IPortBus` | `interface` | `ReadPort(ulong)`, `WritePort(ulong, byte)`, `WakeProcessor(ulong)` |
| `IPortUse` | `interface` | `ReadPort(ulong)`, `WritePort(ulong, byte)`, `WakeProcessor()` |
| `IPortController` | `interface : IPortUse, IDisposable` | Composition "device on the bus + disposal" |
| `ReadPortResult` | `readonly record struct` | `(byte Data, BiosStatus Status)` |
| `IProcessorPolicy` | `interface` + `Default` | `ShouldContinue(in ProcessorFault)`; `Default` - cached singleton |
| `IReadOnlyLogOptimization` | `interface` | `Id`, `GetLogs()` |
| `OptimizationId` | `readonly struct` | Validated identifier `[a-z0-9.-]{1,128}` |
| `OptimizationLogEntry` | `readonly record struct` | `(int Pass, string Message)` |
| `DeviceInfo` | `readonly record struct` | `(int Id, uint Sector, string? Name)` |
| `IReadOnlyNativeBuffer` | `interface` | `Length: nuint`, `this[nuint]: byte`, five `CopyTo` overloads |

### Port bus

**`IPortBus`** - the "I/O only" port bus: no registrations, no validators. Addresses are `ulong`. `ReadPort` returns `ReadPortResult` (data + status), `WritePort` returns `BiosStatus`, `WakeProcessor` - `bool`. The XML explicitly instructs: "check `Status` first, then `Data`".

**`IPortUse`** - the contract of a device on the bus. Difference from `IPortBus`: `ReadPort` returns just `byte` without a status, `WakeProcessor()` - without an address (wakes itself). Offsets are relative to the start of the device's sector.

**`IPortController`** - the composition `IPortUse + IDisposable`, a marker for "device with resources". Its XML `<remarks>` states: dispose is called by the bus owner; the device must not be used after dispose.

**`ReadPortResult`** - `readonly record struct (byte Data, BiosStatus Status)`. Both values are required by the constructor; there is no default `Status`. XML on `<param>` exists, and the `IPortBus.ReadPort` XML instructs to check `Status` first and only then read `Data`.

### Processor

**`IProcessorPolicy`** - the processor stop policy on `ProcessorFault`:

```csharp
public interface IProcessorPolicy
{
    public static IProcessorPolicy Default { get; } = new DefaultProcessorPolicy();
    private class DefaultProcessorPolicy : IProcessorPolicy
    {
        public bool ShouldContinue(in ProcessorFault fault) => fault.Status == BiosStatus.Success;
    }

    TimeSpan SleepWaitTimeout => TimeSpan.FromMilliseconds(15);

    bool AllowUnsafeOpCodes => false;

    bool ShouldContinue(in ProcessorFault fault);
}
```

### Optimizations

**`OptimizationId`** - a `readonly struct` with validation. Accepts only `[a-z0-9.-]`, length 1..128. The constructor throws on invalid input, `TryParse` - does not throw (for parsing user input). `default(OptimizationId)` is the only invalid value (`IsValid == false`, `Value == null`). Comparison - `StringComparison.Ordinal` (`Equals`, `CompareTo` via `String.CompareOrdinal`), with `==`, `!=`, `<`, `>`, `<=`, `>=` operators. Culture does not affect - WAsm-safe.

**`OptimizationLogEntry`** - `readonly record struct (int Pass, string Message)`. The XML summary describes an immutable optimizer journal entry (pass number and message); `<param>` docs exist for `Pass`/`Message`.

**`IReadOnlyLogOptimization`** - `Id: OptimizationId`, `GetLogs(): IReadOnlyList<OptimizationLogEntry>`. The XML `<remarks>` on `GetLogs` states that it returns a snapshot: a new list on each call, not updated when new entries are appended. The inline comment `// снимок` next to the method remains.

### Devices and results

**`DeviceInfo`** - `readonly record struct (int Id, uint Sector, string? Name)`. XML on the struct and `<param>` exists. `Name` is nullable `string?`.

**`IReadOnlyNativeBuffer`** - a read-only buffer: `Length: nuint`, `this[nuint index]: byte`, and five `CopyTo` overloads: `(Span<byte> destination, nuint start, nuint length)`, `(Span<byte> destination, int start, int length)`, `(Span<byte> destination, nuint length)`, `(Span<byte> destination, int length)` and `(Span<byte> destination)`. Only `Length` and the indexer have XML comments. Despite "Native" in the name, the interface itself is managed. The implementation may be over `NativeMemory`, but that is the concern of the implementing layer (see [WAsm](#wasm--cross-platform)). Additional helpers (`ToArray`, `CopyTo` with `Span`/`Memory`/`Stream`/typed elements, `TryCopyTo`, `Read<T>`) are provided by the separate static class `ReadOnlyNativeBufferExtensions` in `Nantuc.VmApplication.Extensions.DeviceCtx` (`Nantuc.VmApplication.Extension/DeviceCtx/ReadOnlyNativeBufferExtensions.cs`); they are not part of `Contracts`.

**Measurement results** - `TimeSimulationResult` was removed from `Contracts` in 0.36. A run now returns `ProcessorResult(ProcessorFault Fault, TimeSpan Elapsed, long Steps)`, declared in `Nantuc.Common` (`ProcessorFault.cs`). `Elapsed` is measured only when the timer is enabled (`LaunchOptions.ShowTimer`).

## API examples

**Reading/writing through the port bus:**

```csharp
using Nantuc.Common;
using Nantuc.Contracts;

void WriteByte(IPortBus bus, ulong address, byte value)
{
    BiosStatus status = bus.WritePort(address, value);
    if (status != BiosStatus.Success)
        Console.Error.WriteLine($"write failed: {status}");
}

byte ReadByteChecked(IPortBus bus, ulong address)
{
    ReadPortResult r = bus.ReadPort(address);
    if (r.Status != BiosStatus.Success)
        throw new InvalidOperationException($"read failed: {r.Status}");
    return r.Data;
}
```

**Implementing a device on the bus:**

```csharp
public sealed class UartDevice : IPortController
{
    public byte ReadPort(ulong offset) => offset switch
    {
        0 => 0x00, // RX (no data)
        _ => 0x00,
    };

    public void WritePort(ulong offset, byte value)
    {
        if (offset == 1) Console.Write((char)value); // TX
    }

    public void WakeProcessor() { /* nothing */ }

    public void Dispose() { /* release resources */ }
}
```

**Checking the policy after a fault:**

```csharp
IProcessorPolicy policy = IProcessorPolicy.Default;

ProcessorFault fault = new(
    Status: BiosStatus.DivOnZero,
    FaultData: 0,
    InstructionPointer: 0x40,
    OpCode: OpCode.DIV);

if (!policy.ShouldContinue(in fault))
    Console.Error.WriteLine($"stop: {fault.Status}");
```

**Working with an optimization identifier:**

```csharp
// Valid id: lowercase ASCII only
var id = new OptimizationId("ir");
Console.WriteLine(id.Value);      // "ir"
Console.WriteLine(id.IsValid);    // true

// Parsing user input
if (OptimizationId.TryParse("inline.func", out var parsed))
    Console.WriteLine(parsed);
else
    Console.Error.WriteLine("invalid id");

// default - the only invalid value
OptimizationId invalid = default;
Console.WriteLine(invalid.IsValid);          // false
Console.WriteLine(invalid);                   // "OptimizationId(invalid)"
```

**Snapshot of optimization logs:**

```csharp
IReadOnlyLogOptimization log = /* ... */;
OptimizationId id = log.Id;
IReadOnlyList<OptimizationLogEntry> entries = log.GetLogs();

foreach (OptimizationLogEntry e in entries)
    Console.WriteLine($"[pass {e.Pass}] {e.Message}");
```

## How close the module is to the user

Medium. Contracts are what the extension author and the `VmApplication` user see, but not what a Nantuc C program author writes.

- The extension author (custom device, disassembler, debugger) implements `IPortUse`/`IPortController`/`IReadOnlyNativeBuffer` - and this is their main entry into the platform.
- The optimization compiler author works with `OptimizationId`/`OptimizationLogEntry`/`IReadOnlyLogOptimization`.
- A Nantuc C/nanasm program author does not import this module - they work through `VmApplication`.

**What you should do:**
- Implement `IPortUse` (not `IPortBus`) for your own devices; `IPortBus` is the bus, not a device.
- Read `ReadPortResult.Status` first, `Data` - only if `Success`.
- Use `OptimizationId.TryParse` for user input and the constructor - for known-valid constants.
- Return `in ProcessorFault` from the kernel and accept it `in` in `ShouldContinue` - without copying.
- `IProcessorPolicy.Default` is a cached singleton (static initializer); for production with special policy requirements - your own implementation.

**What you should not do:**
- Read `Data` without checking `Status` - `ReadPortResult` has no "success" default; both values must be supplied and `Status` is the error indicator.
- Implement `IPortBus` in your code without real device registration - that is not a "device", but a "bus".
- Rely on the `Default` policy in production without understanding that it continues only for `BiosStatus.Success` (it returns `false` for `NullDeviceOutput`, `NullDeviceInput` and every other non-`Success` status).
- Cache `IReadOnlyLogOptimization.GetLogs()` - it is a snapshot by contract (see `<remarks>` on the interface method); each call returns a new list and later appended entries are not reflected.
- Assume `Default` is "a new instance on each call" - it is a cached singleton.
- Use an `IPortController` after `Dispose` - the bus owner calls `Dispose`, and the device must not be used afterwards.

## Special information

### WAsm / cross-platform

| Aspect | Status | Comment |
|---|---|---|
| Building for WAsm | - | No `unsafe`, `DllImport`, `LibraryImport`. All types are `interface`/`readonly struct`. Builds for `browser-wasm` without csproj changes. |
| `Interlocked` / `Volatile` | - | Not used. `IProcessorPolicy.Default` is a `static` property with a cached instance (static initializer). |
| `Regex` / trimming | - | Regex is not used; there is no reflection, `Type.GetType`, `Activator.CreateInstance`, `dynamic`. `OptimizationId` validates the string character by character (`foreach (char c in value)`, without `Regex`). Trimming-compatible. |
| AOT | - | No `Expression.Compile`, `MakeGenericMethod`/`MakeGenericType`. `in ProcessorFault` - AOT-friendly. |

**Bottom line:** the contracts are fully compatible with WAsm (interpreter and AOT) and trimming.

### `OptimizationId` format

- Allowed characters: `[a-z0-9.-]`. Lowercase ASCII only; `_`, `:`, `/`, spaces are forbidden.
- Length: 1..`MaxLength = 128`.
- `default(OptimizationId)` is the only invalid value; the constructor `new OptimizationId(...)` always yields a valid instance (or throws).
- Comparison - `StringComparison.Ordinal` / `String.CompareOrdinal`; culture-independent.
- Persistence / well-known ids: the XML summary calls the identifier stable and says well-known identifiers are exposed as static fields, but the `<remarks>` and the code say the opposite - well-known identifiers are **not exposed as fields**; create ids via the constructor or `TryParse`. There are no static fields with well-known ids in the code.

### `IProcessorPolicy` as a contract

- `Default` is a static property with a **cached instance** of `DefaultProcessorPolicy` (static initializer). Created once on first access to the `IProcessorPolicy` type; repeated reads of `Default` return the same instance.
- `DefaultProcessorPolicy.ShouldContinue` returns `true` only for `BiosStatus.Success`; for `NullDeviceOutput`, `NullDeviceInput` and every other non-`Success` status it returns `false`. The default interface members provide `SleepWaitTimeout` = 15 ms and `AllowUnsafeOpCodes` = `false`.
- The private nested class is a non-standard solution for contracts, but acceptable: the "default policy" is part of the contract, not a separate implementation in `Kernel`.

### `IPortBus` vs `IPortUse`

- `IPortBus.ReadPort(ulong address)` -> `ReadPortResult (Data, Status)` - an address on the bus, the status is returned.
- `IPortUse.ReadPort(ulong offset)` -> `byte` - an offset within the device's sector, no status. Errors - either an exception or `0` (not documented).
- `IPortBus.WritePort(ulong, byte)` -> `BiosStatus` - the error is returned.
- `IPortUse.WritePort(ulong, byte)` -> `void` - errors are not returned; the implementation either throws or swallows.
- The asymmetry is by design: the bus knows about errors, the device does not. The consumer must understand at which level they are working.

### Endianness

Not defined in `Nantuc.Contracts`. `OptimizationId` is character-based, not related to endianness. `ReadPortResult`/`DeviceInfo` - already unpacked values. The byte order on the wire is the concern of `Kernel`.

### Platform limitations

- Target framework: `net10.0`. `Contracts` itself has no `extension` blocks (the extension members on `IReadOnlyNativeBuffer` live in `Nantuc.VmApplication.Extensions`).
- There is no `unsafe` in this module.
- `Nullable=enable`, `ImplicitUsings=enable`.
- `[DebuggerDisplay]` is present only on `OptimizationId`. On `ReadPortResult`/`OptimizationLogEntry`/`DeviceInfo` - not; `record struct` generates a normal `ToString()` out of the box.

### What this module does not do

- It does not contain implementations - only interfaces and DTOs. The only exception is `private class DefaultProcessorPolicy` inside `IProcessorPolicy` (this is the "default policy", part of the contract).
- It does not contain mutable state, caches or counters; the only cached object is the static `IProcessorPolicy.Default` instance.
- It knows nothing about `ManagerDevices`, `MemoryBus`, `Processor` - only about `BiosStatus` and `ProcessorFault` from `Common`.
- It does not declare `ProcessorResult`: that record struct lives in `Nantuc.Common`.
- It does not implement `IReadOnlyNativeBuffer` over `NativeMemory` - it only declares the interface; the implementation is in the layer that knows about `NativeMemory`.

Rule for "where to put a type": a primitive without behavior -> `Common`; an interface/contract -> `Contracts`; anything that executes or stores state -> `Kernel`.
