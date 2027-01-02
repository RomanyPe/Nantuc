# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

Order of sections within a version:
**Added -> Changed -> Deprecated -> Removed -> Fixed -> Known limitations**.

Short labels:
- **BREAKING** - a backward-incompatible change; may break user code when upgrading.

## [0.57.0] - 2027-01-02

### Added
- **`BulkMemoryDevice` block write:** the device now copies a selected memory array into the RAM of a target device itself. Ports follow `BulkMemoryPortLayout`: `TargetAddress` (0), `Length` (1), `Trigger` (2), and read-only `Status` (3). The target address and length are 64-bit values assembled byte-by-byte into an 8-byte little-endian circular buffer: the first written byte is the least significant one, and every ninth and subsequent byte overwrites the oldest one, so each new value requires eight writes. Writing any value to `Trigger` starts the copy from the beginning of the selected array; `ReadPort(Status)` returns `BulkMemoryTransferStatus`. Host-side reports are exposed via `LastTransferStatus`, `LastError`, `BytesTransferred`, and `TransferCount`.
- **Replaceable array selection:** added `IMemoryArraySelector` (the source of the selected array) and `IBulkMemoryTarget` (the destination RAM abstraction). `BulkMemoryDevice` accepts either a `DeviceContext` (wrapped by `DeviceContextMemoryTarget`) or a custom `IBulkMemoryTarget`, and its `Selector` can be replaced at runtime. `DeviceContextMemoryTarget` uses `DeviceContext.TryLoadData`, so the write does not change the heap pointer and can be performed from the port handler while the target program is running.
- **`MemoryArraySelectorDevice`:** a separate port device implementing `IMemoryArraySelector`. It maintains an ID/name registry of arrays (`RegisterArray`, `TryRegisterArray`, `UnregisterArray`, `TrySelect(uint)`, `TrySelect(string)`, `ClearSelection`). Port protocol in `ArraySelectorPortLayout`: `Data` (0) accepts either a 4-byte little-endian ID ring or UTF-8 name bytes, `Commit` (1) applies the selection, `Mode` (2) switches between ID and name input, `Reset` (3) clears input/selection, and `Status` (4, read-only) reports none/selected/error. Auto IDs start at 0.
- **Tests:** added `BulkMemoryDeviceTests` covering byte-wise value accumulation and wrapping, successful/failed transfers, source and target bounds, zero-length transfers, selector replacement, selector registration/selection by ID and name (including UTF-8), reset, and end-to-end VM programs that trigger block writes into their own RAM.

### Known limitations
- The array ID in `MemoryArraySelectorDevice` remains 32-bit (4 bytes); only the destination address and length accept full 64-bit values.
- A transfer always copies from the start of the selected array; there is no source offset port.
- The device is intended for synchronous port-handler use on the thread executing the target program and is not thread-safe for concurrent host access.
- Names entered through selector ports are limited to 256 bytes of UTF-8.

## [0.56.0] - 2026-01-02

### Added
- **`ABORT` opcode:** added `OpCode.ABORT` (47) with a 64-bit `BiosStatus` immediate. The new `ABORT status` instruction returns the specified status (for example, `ABORT SegmentationFault`), so user code such as a custom allocator can raise a fault explicitly. `NanasmLanguageDefinition.BiosStatusMap` maps `BiosStatus` names to enum values without reflection, and `AssemblerParser` now accepts those names anywhere a numeric operand is expected.
- **`PROBE` opcode:** added `OpCode.PROBE` (48). `PROBE Reg1, Reg2` checks whether a device is registered for the port address in `Reg1` and writes `1` to `Reg2` if it is, otherwise `0`; it does not read, write, or wake the device and always returns `Success`. Added `PortBus.HasDevice(ulong)` for the side-effect-free presence check.
- **Bytecode documentation:** described the `ABORT` and `PROBE` instructions, their encodings, syntax, and behavior in `docs/bytecode.md` and `docs/bytecode.ru.md`.
- **NaNasm syntax highlighting:** `scripts/generate-syntax.csx` now reads `NanasmLanguageDefinition.BiosStatusConstValues` and emits a dedicated `constant.language.bios-status.nanasm` pattern; the regenerated `syntaxes/nanasm.tmLanguage.json` highlights every `BiosStatus` name.

### Changed
- **`Processor.IsTerminal`:** now also checks that the status does not exceed `BiosStatusExtension.LastValue`; the terminal statuses remain `EndProgram`, `NotImplementedOpCode`, `NotSupportedOpCode`, `UnsafeOpCodeForbidden`, `HostStopped`, and `InfinityLoop`, while other non-`Success` statuses continue to be decided by `IProcessorPolicy.ShouldContinue`.

## [0.55.0] - 2026-01-02

### Added
- **Source spans / debug information:** added `SourceSpan` (`Nantuc.Diagnostics`) with file name, start/end line and column, start offset, and length; `ASTNode.SourceSpan` is populated by the C parser, and `AsmItem.SourceSpan` by the assembler parser and code generator. `AssemblerBase` now tracks the current span (`CurrentSourceSpan`, `PushSourceSpan`), and both assemblers expose `DebugSymbols` (byte offset, length, span): `DirectAssembler` records them during emission, while `IRAssembler` derives them from `AsmItem.SourceSpan` so they survive IR transformations. `CodeException.SourceSpan` exposes the error location to library users, `ErrorReporter.CurrentSourceSpan` and explicit `Throw(..., SourceSpan, ...)` overloads provide the ambient/explicit location, and `DiagnosticResult.SourceSpan` carries it through hosting. The C and Nanasm parsers, inline asm, and generated instructions now fill spans; CLI diagnostics print the source location when available. Added `SourceSpanTests`.
- **Error message providers:** added `IErrorMessageProvider.GetMessage(ErrorCode, SourceSpan, args)` with a backward-compatible default implementation; `DefaultErrorMessageProvider` now prepends the `SourceSpan` location to messages that do not already contain a file/location prefix, and `ErrorReporter` passes the current or explicit span to the provider. Existing `GetMessage(code, args)` behavior and custom providers remain compatible.

## [0.54.0] - 2026-01-01

### Added
- **Source spans / debug information:** added `SourceSpan` (`Nantuc.Diagnostics`) with file name, start/end line and column, start offset, and length; `ASTNode.SourceSpan` is populated by the C parser, and `AsmItem.SourceSpan` by the assembler parser and code generator. `AssemblerBase` now tracks the current span (`CurrentSourceSpan`, `PushSourceSpan`), and both assemblers expose `DebugSymbols` (byte offset, length, span): `DirectAssembler` records them during emission, while `IRAssembler` derives them from `AsmItem.SourceSpan` so they survive IR transformations. `CodeException.SourceSpan` exposes the error location to library users, `ErrorReporter.CurrentSourceSpan` and explicit `Throw(..., SourceSpan, ...)` overloads provide the ambient/explicit location, and `DiagnosticResult.SourceSpan` carries it through hosting. The C and Nanasm parsers, inline asm, and generated instructions now fill spans; CLI diagnostics print the source location when available. Added `SourceSpanTests`.
- **Error message providers:** added `IErrorMessageProvider.GetMessage(ErrorCode, SourceSpan, args)` with a backward-compatible default implementation; `DefaultErrorMessageProvider` now prepends the `SourceSpan` location to messages that do not already contain a file/location prefix, and `ErrorReporter` passes the current or explicit span to the provider. Existing `GetMessage(code, args)` behavior and custom providers remain compatible.

### Changed
- **BREAKING `NativeMemoryBuffer`:** the `LoadProgram(ReadOnlySpan<byte>, ulong)` method has been renamed to `WriteBytes(ReadOnlySpan<byte>, ulong)` — it actually writes arbitrary bytes at an offset and is not related to program-loading semantics; the `startProg` parameter has been renamed to `offset` for consistency with `CopyTo`
- **`NativeMemoryBuffer`:** memory access in `CopyTo`, `WriteBytes`, and `Clear` has been switched to reference counting (`TryAcquire`/`Release` via `Interlocked.CompareExchange`/`Interlocked.Decrement`), rather than the pair `ObjectDisposedException.ThrowIf(IsDisposed)` + subsequent access to `_ptrRam`; memory freeing is deferred until all active read/write operations complete
- **`NativeMemoryBuffer.Dispose`:** idempotency is ensured via `Interlocked.Exchange(ref _disposed, 1)` — the ownership reference is released exactly once; the actual `NativeMemory.Free` is performed either in `Dispose` if there are no active users, or in `Release` of the last active user
- **`NativeMemoryBuffer.TryAcquire`:** the order “first CAS-increment `_refCount`, then `Volatile.Read(_disposed)`” with rollback via `Release` when a disposed buffer is detected — this guarantees that `_refCount` cannot “resurrect” after `NativeMemory.Free` (unlike the naive scheme `Interlocked.Increment` + check `_disposed`)

### Fixed
- **use-after-free in `NativeMemoryBuffer.CopyTo` (formerly `LoadProgram`):** a race between the `IsDisposed` check and access to `_ptrRam` could lead to reading/writing freed native memory during a concurrent `Dispose`; now the memory is guaranteed to remain alive throughout the entire operation
- **race in `NativeMemoryBuffer.Clear`:** the pair `Interlocked.CompareExchange(ref _disposed, 0, 0)` + `NativeMemory.Clear` could slip between the check and access to already freed memory; now the operation is performed under refcount protection and throws `ObjectDisposedException` if the buffer is disposed

### Known limitations
- **`NativeMemoryBuffer.Read*`/`Write*` and the indexer** remain without an `IsDisposed` check and without reference counting (hot path, checks moved to the `MemoryBus` level) — direct access to the buffer bypassing the bus can still cause use-after-free
- **`NativeReadOnlyView`** checks `buffer.IsDisposed` separately from `buffer.CopyTo`, which now uses a refcount; for the `CopyTo` path the race is closed, but `this[index]` still relies on a non-atomic `IsDisposed` check before accessing the buffer

## [0.53.0] - 2026-12-31

### Changed
- **BREAKING `namespaces`:** `Hosting` -> `Hosting`, `Nantuc.Hosting.Extensions.Execuiton` -> `Nantuc.Hosting.Extensions.Execution`, `Nantuc.Hosting.Emulator` -> `Nantuc.Hosting.Emulation`, `Nantuc.Hosting.Extensions.Emulator` -> `Nantuc.Hosting.Extensions.Emulation`
- **BREAKING `class names`:** the `Vm*` prefixes have been removed from all classes; for optimizer parts and compiler parts, they were replaced with `Compiler`: `VmAstOptimizer` -> `CompilerAstOptimizer`, `VmIROptimizer` -> `CompilerIROptimizer`, `CompilerOptimizator` -> `CompilerOptimizer`. (PS: some changes involve renames but are not listed here)
- **`Processor`:** checks the `_allowUnsafeOpCodes` flag for `*_UNSAFE` opcodes instead of `IProcessorPolicy.AllowUnsafeOpCodes`; the flag is updated only in `Processor.LaunchProgram`

### Removed
- **BREAKING:** the `ENABLE_UNSAFE_OPCODES` flag and `#if ENABLE_UNSAFE_OPCODES`

## [0.52.0] - 2026-12-31

### Added
- **`Nantuc.Compiler` preprocessor:** the parser now preprocesses the token stream before grammar parsing. Added conditional compilation directives `#if`, `#elif`, `#else`, `#endif`, `#ifdef`, `#ifndef`, the `defined` operator, and the null directive `#`. Inactive branches are skipped without parsing; conditionals can be nested.
- **`Nantuc.Compiler` macros:** added `#define` (object-like and function-like, without variadic parameters, `#` stringizing or `##` token pasting) and `#undef` (undefined macro is a no-op). `#if`/`#elif` expressions support integer and character literals, arithmetic, shifts, comparisons, bitwise/logical operators, ternary `?:`, and macro substitution; remaining identifiers evaluate to `0`.
- **`Nantuc.Compiler` pragma foundation:** `#pragma` is recognized, its name and arguments are recorded in `ProgramNode.Pragmas` as `PragmaDirective` entries, and pragmas currently have no effect on compilation. Pragmas in inactive branches are not recorded.
- **`Nantuc C` ternary operator:** added `condition ? whenTrue : whenFalse` as a full expression operator (new `TernaryNode`). Supports nesting, right-associative false branch, full-expression true branch, C precedence relative to `||`, assignment and comma, short-circuit evaluation of only the selected branch, pointer/struct-pointer results, `sizeof`, and constant folding in initializers. Code generation emits branch labels and writes the selected branch directly to the target register; type/signedness resolution, save-depth estimation, CFG/liveness, and canonical-value checks account for the new node. Added `TernaryTests` with positive, type-conversion, side-effect, and syntax-error cases.
- **`Nantuc.Compiler` language definition and syntax:** added `NantucCLanguageDefinition.Directives` and `DirectiveRegex` covering all supported preprocessor directives (`include`, `define`, `undef`, `if`, `ifdef`, `ifndef`, `elif`, `else`, `endif`, `pragma`). `scripts/generate-syntax.csx` now reads directives from the language definition instead of hardcoding `include`, and the regenerated `syntaxes/nantuc-c.tmLanguage.json` highlights every directive and the `?` operator. Added directive drift tests.
- **Diagnostics:** new `ErrorCode` values `Parser_UnclosedDirective` (1211), `Parser_UnexpectedDirective` (1212), `Parser_DuplicateElse` (1213), `Parser_InvalidDirectiveSyntax` (1214), `Parser_InvalidDirectiveExpression` (1215), `Parser_MacroArgumentCountMismatch` (1216), and `Parser_MacroExpansionTooDeep` (1217), with default message templates and error-code documentation.
- **Tests:** added `PreprocessorTests` covering conditional directives, nested and inactive branches, object-like and function-like macros, `#undef`, `defined`, constant expressions, macro-expanded include paths, pragma recording, error codes, and diagnostics.

### Changed
- **`Nantuc.Compiler`:** `#include` is now handled by the preprocessor; it still populates `ProgramNode.IncludesList`, supports a macro-expanded header path, and is ignored in inactive branches.
- **`Nantuc.Compiler`:** `?` was added to the Nantuc C operator set so ternary expressions can be tokenized in both the preprocessor and normal Nantuc C.

## [0.51.0] - 2026-12-30

### Added
- **`Device`:** `public void Step(ref long localSteps)` method for batch updating the step counter and reducing auxiliary expenses for memory synchronization in the main execution loop
- **`DeviceExecutionMode.cs`:** `public enum DeviceExecutionMode { Step, Continuous, ContinuousDebug, None }`, enum for execution modes
- **`DeviceContext & AsyncDeviceContext`:** `DeviceContext.CurrentMode` and `AsyncDeviceContext.CurrentMode` properties for getting the current execution mode of the device.

### Changed
- a check was added to `DeviceContext.Step` and `DeviceContext.BatchStep` to match the execution mode of the device
- a check was added to `AsyncDeviceContext.Step` and `AsyncDeviceContext.BatchStep` to match the execution mode of the device
- the type of execution was changed from `ContinuousDebug` to `DeviceContext.DebugRun` and `AsyncDeviceContext.DebugRun`
- the `get => Volatile.Read(ref ...)` and `set => Volatile.Write(ref ..., value)` properties were replaced with `volatile bool`

## [0.50.1] - 2026-12-30

### Added
- **`Processor.MpscRingBuffer.cs`:** `private sealed class MpscRingBuffer<T> where T : struct`, a circular buffer for processor message throttling, using the MPSC ring buffer algorithm (Vyukov)

### Changed
- replaced `ConcurrentQueue` with `MpscRingBuffer` for both queues
- using properties instead of `Volitale.Read` / `Volitale.Write` for `IsRunning = false` instead of `Volitale.Write(ref _isRunning, false)`, for better readability

## [0.50.0] - 2026-12-30

### Added
- **`Nantuc.Compiler`: arrays in struct fields** - fields can be declared as `T field[N]` (including arrays of pointers and structs). Layout calculation and `sizeof` are supported, indexing `s.arr[i]`, `p->arr[i]`, and nested chains, pointer unwrapping, assignments (including compound and `++/--`), `&s.arr[i]`, and const check. Added tests in `StructTests`.

### Changed
- **`create-code-metrics.csx`**: refactoring without changing the logic — the main scenario is divided into named steps, the report generation is moved to `GenerateReport`, repository paths are normalized in `RepositoryPathNormalizer`, paths and report format are moved to constants
- **refactoring difficult parts in `docs/METRICS.md`** - the most complex methods are broken down into named steps without changing behavior or generated code: `Parser.ParseInlineAsm`, `FunctionAbiTable.Build`/`Visit`, `InterferenceGraph.Build`, `InlineAsmAnalysis.Visit`, `RegisterAllocator.AllocateRegisters`, `CfgBuilder.Stmt`/`Expr`, `Liveness.Run`, `NanasmDecompiler.Decompile`, `Disassembler.Disassemble`, `CoalescingColorer.AssignColors`, `FunctionLabelCollector.Collect`, `VariableAccessAnalyzer.CollectAddressTakenVars`, `ExpressionGenerator.GenerateBinaryOp`/`GenerateFunctionCall`/`GenerateComparisonJump`/`TryResolveExprType`, `AssemblerParser.SplitStatements`, `StringDisassembler.WriteSectionData`, `IRLog.FormatAsmItem`, `Lexer.Tokenize`, and `IROptimizer.Optimize`. AST traversals are translated to a general property `ASTNode.Children`. Metrics are regenerated: cognitive max decreased from 64 to 21, number of members in severe range - from 27 to 5, minimum MI increased from 21.4 to 28.4

## [0.49.0] - 2026-12-28

### Added
- **`ErrorCodeExtension.cs`** - extensions similar to `*Extension.cs` from Common

### Changed
- **BREAKING:** property `DiagnosticsCompilerExtension.ErrorCodesValidateTable` moved to `ErrorCodeExtension`
- **`create-code-metrics.csx`**: updated to get the list of projects

## [0.48.0] - 2026-12-26

### Added
- **`Nantuc.Hosting.Extensions`**: new `NanasmDecompiler` that converts a `DisassemblyResult` back into compilable Nanasm source - `DisassemblyResult.ToNanasm()`, `CompilationResult.DecompileToNanasm(int? codeSize = null)` and `NanasmDecompiler.Decompile(...)`. It restores all instruction forms, replaces control-flow targets and absolute memory/data addresses with generated labels (`label_1`, `label_2`, ...), and emits the `.data` section as raw `.byte` directives without splitting it by type. Added `Disassembler.Disassemble(ReadOnlySpan<byte>, int?, ulong)` to build a `DisassemblyResult` from raw image bytes (used by the CLI).
- **CLI `disasm` decompiler mode**: flags `-tn`, `-toasm`, `-tonanasm` (aliases `-to-asm`, `-to-nanasm`) emit compilable Nanasm instead of the textual listing; with `-s <dir>` the result is saved as `<dir>/result-decompile.nanasm`. The `help` command and CLI READMEs document the new mode. Byte-for-byte reassembly requires the code section size including alignment padding to be passed via `-cs` when the image has a `.data` section.
- **Nanasm `.data` in projects**: `ProjectBuilder` now allows the `.data` section in project `.nanasm` files and asm includes (previously only the standalone parser allowed it), so decompiled sources with data can be built with `nantuc compile`.
- **Tests**: added `NanasmDecompilerTests` (instruction-format round-trip, `.data` round-trip, C-with-data round-trip, alignment/trailing-bytes errors) and CLI tests for the new flags, saved `.nanasm` file, help text, and compile-decompile-compile-run round-trip.

### Changed
- **Compiler**: the automatic trailing `END` is no longer appended when the code already contains an explicit `END` instruction (`AssemblerBase.HasEndInstruction`). Empty projects and pure Nanasm programs without `END` still receive the trailing `END` as before; the change keeps recompiled decompiler output byte-identical.
- **`DefaultFileService.GetNameFiles`**: uses `EnumerationOptions` instead of the previous implementation; unnecessary allocations have been removed by utilizing `HashSet<string>.AlternateLookup<ReadOnlySpan<char>>`.
- **BREAKING:** renaming `IProjectFilesConfig.ExtensionsAsm` -> `IProjectFilesConfig.ExtensionsNanasm`

## [0.47.0] - 2026-12-25

### Added
- **Diagnostics**: new `ErrorCode` values `CodeGen_NotEnoughRegisters` (1320) and `CodeGen_ArgumentIndexOutOfRange` (1321) with default message templates; documented in `docs/error-codes.md` and `docs/error-codes.ru.md`.
- **`Nantuc C` labels and computed goto**: added function-scoped labels (`name:`), direct `goto name;`, GNU-style computed goto (`goto *expr;`), and label addresses (`&&name`, type `void*`). Labels are resolved within one function and live in a namespace separate from variables/functions; duplicates and unresolved references produce `CodeGen_DuplicateLabel` (1318) and `CodeGen_UndefinedLabel` (1319). Code generation emits `JMP` for direct jumps and `LDI` + `JMP_IND` for computed jumps; CFG/liveness, register allocation, and ABI analysis account for the new control-flow edges.

### Changed
- **`Nantuc C` codegen**: `RegisterMap` now reports register-mapping errors through `ErrorReporter.Throw` instead of raw exceptions: `CodeGen_NotEnoughRegisters` when inline-asm locks leave no free register for a remapped scratch role, and `CodeGen_ArgumentIndexOutOfRange` for an out-of-range ABI argument index. `RegisterMap.Arg(int index, ErrorReporter errorReporter)` and `RegisterMap.Create(IReadOnlySet<RegType>? lockedRegisters, out IReadOnlySet<RegType> extraReservedForAllocator, ErrorReporter reporter)` now require the reporter as a mandatory parameter (the overloads without it were removed), and the code generator passes its reporter through.
- **Tests**: added a regression test that exhausts the replacement register pool with inline-asm locks and checks `CodeGen_NotEnoughRegisters`; the new numeric codes are pinned in `CodeExceptionTests`.
- **Compiler docs**: added a "Labels, goto, and computed goto" section to both compiler READMEs covering syntax, semantics, implementation, function-scope/global-label trade-offs, and alternative label designs; updated diagnostics/error-code docs, the error-code validation table, and Nantuc C syntax highlighting for `goto`.
- **Tests**: added `GotoTests` covering direct/backward jumps, entering nested blocks, duplicate/undefined label diagnostics, computed-goto dispatch tables, label-address typing, and ABI/liveness cases where the computed-goto target calls a function.

## [0.46.1] - 2026-12-19

### Added
- `generate-syntax.csx`: generator script for `nanasm.tmLanguage.json` and `nantuc-c.tmLanguage.json`

### Changed
- Moved automation scripts to the `scripts` folder
- Renamed automation script extensions from `*.cs` to `*.csx`

## [0.46.0] - 2025-12-19

### Added
- **DefineConstants**: `ENABLE_UNSAFE_OPCODES` — for compiling and executing unsafe opcodes.

### Changed
- Everything related to `*_UNSAFE` opcodes, as well as the opcodes themselves, is now inside `#if ENABLE_UNSAFE_OPCODES` blocks.

## [0.45.0] - 2026-12-18

### Added
- **`Nantuc C` inline asm operands**: added `asm (r1 = i, out = r1, r0 = 100, r9) { ... }`. `reg = variable` is an input bridge (load before asm; `const` variables are read-only), `reg = integer constant` is materialized with `LDI`, `variable = reg` is an explicit output bridge (store after asm), and a bare `reg` locks that register for register allocation. A register may be used once as input and once as output (inout pair); all mentioned registers are reserved for the function, and locked scratch registers remap `RegisterMap` roles to free registers. Input RHS is currently limited to a scalar C variable or integer constant; the old `asm { ... }` syntax is preserved.
- **Tests**: added `InlineAsmTests` covering variable/global/stack/const/narrow-type bridges, bare locks, scratch-role remapping, old syntax, and invalid operands.

### Changed
- **`Nantuc C` codegen**: `ExpressionGenerator.GenerateExpression(expr)` is now a compatibility wrapper over `GenerateExpression(expr, targetReg)`; the duplicated dispatch switch is removed, and all internal call sites pass the destination register explicitly (`RegType.r0` where the previous behavior relied on the default). Generated bytecode is unchanged.
- **`Nantuc C` codegen**: introduced symbolic register roles (`RegisterMap`: `Scratch0..Scratch4`, `AddrScratch`, `ReturnReg`, `Arg`) and per-function reserved-register plumbing in `RegisterAllocator`/`FunctionContext`. The default mapping still resolves to `r0..r4`/`r27`, so generated bytecode is unchanged; locked registers can remap scratch roles to free registers and reserve replacements from RA.
- **`Nantuc C` ABI / register allocation (Stage 2)**: scratch roles moved to `r22..r27`, so home registers are now `r0..r21` (22 allocatable registers, same count as before). Leaf functions may place parameters and locals in `r0..r3`; parameters prefer their incoming ABI registers, so `int sum(int a, int b) { return a + b; }` now compiles to 3 instructions (`ADD r0, r1; CASTS.S32 r0; RET`) instead of 6. Non-leaf functions reserve `r0..r3` for ABI calls, callee-saved home registers are `r4..r21`, and parameter marshalling supports parallel moves/cycles. Inline asm locks still remap scratch roles and reserve replacements.
- **`Nantuc C` ABI / register allocation (Stage 3)**: non-leaf functions may now also allocate variables in `r0..r3` when their live range does not overlap a call instruction. `RegisterAllocator` computes call-clobbered variables (used by a call instruction or live across it) and forbids `r0..r3` for them; functions with inline asm still reserve `r0..r3`. Caller-save around calls no longer saves/restores `r0..r3` (restoring `r0` would destroy the call result); call-aware coloring guarantees no live variable occupies them at a call.

## [0.44.0] - 2026-12-18

### Changed
- **Nantuc.Kernel**: restored alignment checks for memory read methods.
- **`Nantuc C` ABI**: leaf functions (no calls/indirect calls/inline asm) no longer save/restore registers in their prologue/epilogue; callers save only the intersection of their used registers with the callee's clobber set. Non-leaf functions save the transitive clobber set of leaf functions they call (including indirect calls). `int sum(int a, int b) { return a + b; }` shrank from 10 to 6 instructions.
- **Tests**: added `AbiTests` (disassembly length/no `PUSH`/`POP` for leaf functions + caller-before-callee preservation regressions) and a CLI test for the shorter leaf ABI.

## [0.43.0] - 2026-12-15

### Changed
- **BREAKING:** Updated the convention for `ErrorCode.Parser_*` and `ErrorCode.Lexer_*` to require 1 argument (the file name); error messages now display the file where the error occurred.

## [0.42.2] - 2026-12-14

### Added
- `Nantuc.Benchmarks`: Added total step count per case to the output.

### Changed
- `Nantuc.Benchmarks.Core`: Reduced benchmark case execution time.
- `Nantuc.Kernel.Device`: Inlined the `Step` method into `RunSimulation*`; `StepCounter` is now updated every 4,095 steps and whenever the processor enters a sleep/idle state.

## [0.42.1] - 2026-12-12

### Added
- Several compiler regression tests for recent changes

### Changed
- `ExpressionGenerator.GenerateFunctionCall` now accepts `RegType targetReg` as its second parameter, ensuring full symmetry with other generation methods

### Fixed
- `x = value` assignment path now emits directly into the home register of `x`

## [0.42.0] - 2026-12-11

### Added
- `live-objects.md`: added file to document the lifecycle of unmanaged objects

### Changed
- `ManagerDevices`: replaced `lock` with `Interlocked` for `Dispose`
- `ManagerDevices`: no longer calls `Dispose` automatically if device registration fails
- `Emulator`: added checks to verify that `Device` is registered; calls `Dispose` on the `Device` if registration is rejected
- `Processor.Abort()`: prevents modifying the `IsRunning` flag; forcefully halts the processor in `Step` when `_aborted = true`

### Fixed
- prevented `LaunchProgram` and `Reset` from modifying processor state (setting the `IsRunning` flag to `true`) after `Processor.Abort()` is called

## [0.41.1] - 2026-12-11

### Fixed
- background display; the background is now set to a specific color

## [0.41.0] - 2026-12-11

### Added
- `HostProject` — extended with a syntax highlighting facade. In addition to the existing `NanasmMnemonics` (`NanasmLanguageDefinition.MnemonicRegex`), `AsmRegisters` (`NanasmLanguageDefinition.RegisterRegex`), and `NantucCKeyword` (`NantucCLanguageDefinition.KeywordRegex`), four new static properties have been added:
  - `NanasmOpCodeSizes` -> `NanasmLanguageDefinition.OpCodeSizeRegex` (operand size modifiers: `S8`/`S16`/`S32`/`S64`);
  - `NanasmDirectives` -> `NanasmLanguageDefinition.DirectiveRegex` (assembler directives: `.section .text|.data|.bss`, `.byte`, `.word`, `.dword`, `.quad`, `.ascii[z]`, `.string`, `.space`, `.zero`, `.code`, ...);
  - `NantucCControlFlow` -> `NantucCLanguageDefinition.ControlFlowRegex` (branching/loops/jumps: `if`, `else`, `while`, `for`, `do`, `break`, `continue`, `return`);
  - `NantucCTypeAndStorage` -> `NantucCLanguageDefinition.TypeAndStorageRegex` (built-in types, storage class specifiers, `const`/`int`/`ulong`/`void`/...).
- **Nantuc.Samples.InWeb** (`Home.razor` demo page): multi-file editor — a file list in the left panel with `main`/`include` badges, file creation/deletion, and `Make main` (toggling between `SaveFileProject` and `SaveFileInclude`). If no file is marked as `main`, the first file in the list is passed as the primary project file (the compiler searches for the `main()` function rather than a specific file, so strict validation isn't necessary).
- **Nantuc.Samples.InWeb**: automatic syntax highlighting profile selection based on file extension — `.nanasm` uses `NanasmMnemonics` / `NanasmOpCodeSizes` / `NanasmDirectives` / `AsmRegisters`; all other files use `NantucCKeyword` / `NantucCControlFlow` / `NantucCTypeAndStorage`. Both profiles also recognize comments (`//...` for Nanasm, `//...` and `/*...*/` for Nantuc C), string literals, numbers (`0x...`, `0b...`, decimal), and identifiers before `(` (call highlighting, similar to VS Code).
- **Nantuc.Samples.InWeb**: split the single output window into **Compiler Output** and **VM Output (UART/console)** panels.
- **Nantuc.Samples.InWeb**: added a sidebar for launch parameters (`StartAddress` in hex, `StepLimit`, `ShowTimer`), passing values directly into `LaunchOptions`.
- **Nantuc.Samples.InWeb**: added a **Disassemble** button using `CompilationResult.DisassembleToString()` (compiles with `optimize: false` for readability without instantiating a VM).
- **Nantuc.Samples.InWeb**: live UART output updates. The VM writes to a thread-safe `TextWriter`, while a background pump copies a snapshot to the UI every ~80 ms — output appears incrementally rather than waiting for `Run` to finish.
- **Nantuc.Samples.InWeb**: added an `exit-info` status line after execution — displaying `r0` (via `GetRegistersSnapshot()[RegType.r0]`), `BiosStatus.AsText`, `IP` on fault, `steps`, and `elapsed` (the last two appear only when `ShowTimer` is enabled); the **Registers** panel dumps `SnapshotRegisters.Enumerate()` formatted as `regName: 0x...`.
- **Nantuc.Samples.InWeb**: reserved a **Debug** button (`disabled`, with an "in development" tooltip) for upcoming `DebugRun` / `RunStepMode` / `StepDebug` features.

### Changed
- **Nantuc.Samples.InWeb**: migrated from `CompileToIR(baseAddress, optimize)` to `Compile(baseAddress, optimize)` — ready-made optimizers are not yet available, so the `optimize` flag is reserved for future use; it is passed as `false` for both disassembly (for readability) and execution (for CLI parity).
- **Nantuc.Samples.InWeb**: switched to `AsText()` methods (`BiosStatus.AsText`, `IdState.AsText`, `RegType.AsText`, etc.) instead of `ToString()` when rendering statuses, opcodes, and registers.
- **Nantuc.Samples.InWeb**: moved the dark theme from component-scoped CSS to the global `app.css`; only rules for `runtime-section` and `registers-panel` remain in the scoped file.
- **Nantuc.Samples.InWeb**: `HostFactory.CreateDefault()`, `SynchronousIOStream`, and the live writer are now instantiated per run inside `using` blocks — native handles do not outlive the method, eliminating the need for manual resource cleanup on page navigation.

### Fixed
- **Nantuc.Samples.InWeb**: a named regex group containing a hyphen (`(?<opcode-size>...)`) crashed the component during type initialization — .NET interprets `(?<a-b>...)` as a **balanced group** and throws a `RegexParseException` (`UndefinedNamedReference, b`). Renamed the group to `opcodesize`. General rule: when wrapping library regexes, group names must match `^\w+$` (hyphens are invalid).
- **Nantuc.Samples.InWeb**: implicit Razor expressions containing a method call with a string argument (`@regValue.ToString("X16")`) rendered as literal `@...` text — wrapped them in explicit `@( ... )` expressions.
- **Nantuc.Samples.InWeb**: the busy flag (`IsBusy`) is now reset inside a `finally` block so that compilation failures or VM faults no longer leave the **Run** button permanently disabled.

### Known Limitations
- `NanasmDirectives` (`DirectiveRegex`) uses unescaped dots in alternations (`.section`, `.byte`, ...), which can occasionally cause false-positive highlighting on strings like `Xsection`. This is expected behavior from the library regex, and the sample uses it as-is.
- `Nantuc.Samples.InWeb` uses the same `StartAddress` for compilation `baseAddress`, `loadAddress`, and the VM start address — while these three values can be separated in the UI, the sample keeps them unified (in the library, `LaunchOptions.StartAddress` is independent of the load address).
- **Debug mode** (`DebugRun` / `RunStepMode` / `StepDebug`) is not yet implemented in the sample — the button acts as a placeholder.
- The editor lacks semantic code analysis: a missing or duplicate `main()` function is only caught during compilation via standard compiler diagnostics.

## [0.40.0] - 2026-12-11

### Added
- `IReadOnlyNativeBuffer` methods:
  - `void CopyTo(Span<byte> destination, nuint start, nuint length);`
  - `void CopyTo(Span<byte> destination, int start, int length);`
  - `void CopyTo(Span<byte> destination, nuint length);`
  - `void CopyTo(Span<byte> destination, int length);`
  - `void CopyTo(Span<byte> destination);`
- `ReadOnlyNativeBufferExtensions` — a static extension class for `IReadOnlyNativeBuffer`
- `Processor`: `Abort` method and `IsAborted` flag (checked in `Processor.Step` to prevent executing any CPU instructions; triggered on `DeviceCore.Dispose`)
- `Nantuc.Benchmarks`: added `elapsed` time info, execution duration ratio between C and Asm (in addition to MIPS), and an execution time table

### Changed
- Rewrote RAM-to-`Span`/`Array` copying logic to use `ReadOnlyNativeBufferExtensions` instead of a manual loop
- `DeviceCore`: `Processor` and `MemoryBus` fields are now `readonly`
- `MemoryBus`: `NativeMemoryBuffer` field is now `readonly`; `Length` is now cached in a `readonly` field instead of being recalculated via a `NativeMemoryBuffer` method
- `DeviceCore`: throws `ObjectDisposedException` instead of `NullReferenceException`
- Updated packages for `Nantuc.Benchmarks.BenchmarkDotNet` and `Nantuc.CLI`

### Known Limitations
- Treating the MIPS metric in `Nantuc.Benchmarks` as absolute truth is not recommended (it should only be used as a rough indicator of raw throughput). `Nantuc C` code often reports higher MIPS due to a larger number of simple instructions (`CASTZ`, `CASTS`), whereas `Nanasm` actually executes faster because it requires fewer operations.

## [0.39.0] - 2026-12-11

### Added
- **Nantuc.Benchmarks**: `-q` / `-v` flags to select output mode — `Quiet` (one line per test + summary), `Normal` (compact stats, default), `Verbose` (per-iteration log and full percentile table, previous behavior);
- **Nantuc.Benchmarks**: `--csv` flag — exports `test,iter,elapsed_s,mips,steps` to a `.csv` file next to the text log;
- **Nantuc.Benchmarks**: `--isolate` flag — runs each benchmark in a child process of the **same binary**, removing JIT/GC cross-contamination between tests (matches BenchmarkDotNet's default launch strategy);
- **Nantuc.Benchmarks**: `--parallel N` flag (used with `--isolate`) — caps concurrently running children via `SemaphoreSlim`, default `1`;
- **Nantuc.Benchmarks**: `--child <Name>` / `--json <path>` — internal child entry point. `Environment.ProcessPath` is used as the executable, with a fallback to `dotnet exec <entry.dll>` via `Assembly.GetEntryAssembly().Location` for `dotnet run` / `dotnet <dll>`;
- `ChildResult` (`Name`, `IsAsm`, `Runs`, `Warmup`, `StepsOnce`, `ElapsedSeconds`, `Mips`, `Disassembly`) — JSON DTO transferred between parent and child;
- `BenchSummary` (`GroupName`, `IsAsm`, `TrimmedMips`, `PeakMips`, `CvPercent`, `NsPerInstr`) — summary record fed into `PrintSummary`;
- `PrintSummary` — comparative table pairing `X` / `X_Asm` cases: `Asm/C` ratio, `trim10` / `peak` MIPS, `CV%`, `ns/instr` per side. Always printed regardless of output mode;
- `FromRunner` / `FromDto` — unified `BenchSummary` construction from in-process `BenchRunner` and isolated `ChildResult`;
- `AppendStatsCompact` — one-line stats summary used by `Normal` mode;
- `SaveAndPrint` — single save/print helper shared by both parent modes (`txt` + optional `csv`).

### Changed
- **Nantuc.Benchmarks**: `Program.Main` becomes a dispatcher over three paths — `RunChildMode` (`--child`), `RunParentIsolated` (`--isolate`), `RunParentInProcess` (previous behavior);
- **Nantuc.Benchmarks**: `AllCases(int runs, int warmup)` extracted from `Main`; the same case set is now used by all three paths;
- **Nantuc.Benchmarks**: `Program.Main` no longer calls `Console.Clear()` and `Console.ReadLine()` unconditionally — `ReadLine` is gated by `!Console.IsInputRedirected`, `Clear` is removed (it erased errors on early failure);
- **Nantuc.Benchmarks**: `PrintProgress` when `Console.IsOutputRedirected` now emits `[i/N] name phase done/total` lines every 10 iterations instead of remaining silent — progress is visible in CI logs;
- **Nantuc.Benchmarks**: `ParseArgs` adds `-q`, `-v`, `--csv`, `--isolate`, `--parallel`, `--child`, `--json`; unknown flags are reported instead of silently ignored;
- `BenchRunner.TryPrepare` writes compile/load errors to `Console.Error` instead of `Console.Out`, so they are surfaced by the parent process in `--child` mode;
- `BenchRunner.TryPrepare` no longer blocks on `Console.ReadLine()` after a failed `TryLoadProgram`.

### Fixed
- **Nantuc.Benchmarks**: `--child` no longer hangs on failed `TryLoadProgram` — the leaked `Console.ReadLine()` was the cause;
- **Nantuc.Benchmarks**: `-r` / `-w` are validated (`runs > 0`, `warmup >= 0`); invalid values terminate with exit code `2` instead of running with a broken configuration;
- **Nantuc.Benchmarks**: with `-q` enabled, per-iteration spam no longer pollutes the report — `AppendIterations` is only invoked in `Verbose`.

### Known Limitations
- `--isolate --parallel N` lowers absolute MIPS by roughly `1/N` (all children share physical cores). The `Asm/C` ratio remains meaningful because both variants experience the same pressure, but absolute numbers are not comparable with `--parallel 1`;
- `--isolate` does not eliminate intra-test JIT tiering (`warmup` is still required). Per-benchmark process isolation only removes cross-contamination;
- `--isolate` is not supported under `PublishSingleFile` — `Assembly.GetEntryAssembly().Location` is empty in that mode; use an apphost, or drop `--isolate` and stay in-process;
- `-d` under `--isolate` ships disassembly through `ChildResult.Disassembly` (string, not `CompilationResult`); the in-process path still calls `Program!.Value.DisassembleToString()` directly;
- `PrintSummary` reports `-` in the `Asm/C` column when either side produced no steps (prepare failed or the child exited non-zero);
- `Nantuc.Benchmarks.Core` is left untouched — the same `BenchCase`, `BenchRunner`, `Stats`, and `StatsResult` are consumed by both `Nantuc.Benchmarks` and `Nantuc.Benchmarks.BenchmarkDotNet`.

## [0.38.0] - 2026-12-10

### Added
- `DeviceCore` serves as the core for `Device` and `AsyncDevice`, centralizing the shared API for non-`Run`/`Step` methods.

### Changed
- Refactored `Device` and `AsyncDevice` to use the centralized `DeviceCore`, reducing logic discrepancies; `Run`/`Step` remain unchanged.

### Known Limitations
- For performance optimization, `Processor` is cached in the `Device` class and does not rely on `DeviceCore` for hot-path logic; `AsyncDevice` does not cache this reference, which may make it slower—this serves as a reference implementation for using `DeviceCore`.

## [0.37.1] - 2026-12-10

### Changed
- Use `fixed ulong[32]` in the internal `unsafe struct ArrayRegisters` of `Processor`; removed array bounds checks.

## [0.37.0] - 2026-12-10

### Added
- `create-code-metrics.cs` script for generating metrics;
- Support for pointer fields in `Nantuc C` structs (`struct node *next`, `struct node **ppnext`, `int * const p`): field declarations accept full specifications via `ParseDeclSpec` (`*` depth and `const` at each level);
- `StructField` (`C/AST/StructField.cs`) — positional record with `Type` (base name: `"node"`, `"int"`), `Name`, `PointerLevel`, `IsConst`, `IsPointedConst`, `PointedType`, and computed `IsPointer` / `ValueType` (`"node"` / `"node*"` / `"int"`); `Type` serves as the lookup key in `_structTable`, while `ValueType` represents the value type for `GetSizeForType` / `IsSignedType` / LOAD / STORE;
- `FieldInfo.PointerLevel` / `PointedType` / `IsPointer` / `ValueType` — field pointer metadata for code generation;
- `StructLayout.Resolve` resolves self-references (`struct node { struct node *next; }`) and mutual pointers (`struct A { struct B *b; }; struct B { struct A *a; };`) in a single pass: a pointer field does not create a dependency on the pointed type;
- `ExpressionGenerator.PeelForArrow` — strips `*` during `->` navigation so that `p->next->data` looks up `data` in the field's pointed type;
- `StructTests` — 16 test cases: `sizeof` of a pointer field (8) and a struct containing it (8/16/24 depending on alignment), `NULL`, `&n.next`, self-reference `n.next == &n`, chains `p->next->val` / `p->next->next->val` / `n.next->val`, store and reassign through a chain, `(*n.next).val`, heterogeneous structs (`b.f->x`), arrays with pointer fields, and `(*pp)->val`.

### Changed
- `git-commit-changelog.cs` now invokes `create-code-metrics` instead of generating metrics internally;
- **BREAKING:** `StructDeclNode.Fields`: `List<(string type, string fieldName, bool isConst)>` -> `List<StructField>` (AST is non-public, affecting only parser code and `StructLayout`);
- `StructLayout`: accepts `List<StructField>`; size and alignment of pointer fields are fixed (`8/8`), regardless of the pointed type and whether it is already defined;
- `Parser.ParseStructDeclaration`: uses `ParseDeclSpec()` / `DeclaratorShape()` instead of flat parsing; `const` semantics match `ParseScalarVariableTail`;
- `ExpressionGenerator.ResolveMemberAccessType`: third tuple element is now `field.ValueType` instead of `field.Type`; `StatementTypeResolver.ResolveFieldInfo` returns `ValueType` (`field.Type` is kept internally for chain navigation);
- `ExpressionGenerator.MemberAccess`: all calls to `CodeGenUtils.GetSizeForType` / `IsSignedType` / `EmitLoadInd` / `EmitCastToType` switched from `field.Type` to `field.ValueType`;
- `StatementTypeResolver.GetField` / `ExpressionGenerator.GetMemberTypeSize`: field size and signedness now determined via `field.ValueType`.

### Fixed
- `Unknown type 'foo' for memory size` when reading/writing a struct pointer field (`b.f`, `n.next`): the base struct name was passed to `GetSizeForType` instead of the canonical `"foo*"`;
- `b.f->x` / `p->next->val` / `n.next->val` read the lower 4 bytes of the pointer as the field address: `GenerateMemberAddress` for `node.IsArrow` called `GenerateMemberAddress(inner)` instead of `GenerateMemberAccess(inner)` (the pointer itself rather than its address);
- `sizeof(struct node)` for `struct node { int val; struct node *next; }` failed with `StructNotDefined` — self-reference did not resolve because pointer fields were included in the check requiring all nested types to be resolved.

### Known Limitations
- Forward declarations `struct A;` without a body are not supported: mutual pointers work only if both structs are defined in the same file (in any order);
- `typedef` for structs/pointers (`typedef struct node *NodePtr;`) is not supported; basic `typedef` for scalar and pointer types fits the existing `ParseDeclSpec` but requires a separate feature;
- Function-pointer `typedef`s and function fields (`int (*fp)(int)`) are not supported — the parser lacks a function pointer type;
- Aggregate initializers with pointer fields (`struct node n = { 1, &x };`) are parsed, but field types are not validated — the compiler lacks semantic analysis;
- `const` levels are still modeled as a `(prefixConst, ptrConst)` pair: `int const **` and `int * const *` are indistinguishable (inherited from 0.31.0).

## [0.36.0] - 2026-12-09

### Added
- `benchmarks/Nantuc.Benchmarks.Core` - project for benchmark code reuse
- `ProcessorResult` - `public readonly record struct ProcessorResult(ProcessorFault Fault, TimeSpan Elapsed, long Steps)` struct

### Changed
- `Nantuc.Benchmarks.BenchamarkDotNet` and `Nantuc.Benchmarks` use a shared library for data formatting
- **BREAKING:** `Run` and `DebugRun` methods in `Device`, `DeviceContext`, and their `Async*` counterparts now return `ProcessorResult`

### Removed
- **BREAKING:** `TimeSimulationResult`
- **BREAKING:** `Device`, `DeviceContext`, `AsyncDeviceContext`, and `AsyncDevice`: `Action? onLaunch` and `Action<TimeSimulationResult>? onEnd` parameters in `Run`, `DebugRun`, and `RunStep`
- **BREAKING:** `LaunchOptionsDebug` and `LaunchOptions`: `Action? OnLaunch` and `Action<TimeSimulationResult>? OnEnd` properties

## [0.35.0] - 2026-12-09

### Changed
- **Nantuc.Benchmarks.BenchmarkDotNet**: Added VM benchmark output matching the format of `Nantuc.Benchmarks`.
- **Nantuc.Benchmarks**: Began gradual migration into a standalone CLI utility.

## [0.34.1] - 2026-12-08

### Changed
- **`Nantuc C` codegen**: comparisons, binary operations, and register arguments no longer spill simple operands (`NumberNode`, `IdentifierNode`, `sizeof`, `&x`, casts of those) to the expression save-area; comparisons use the left operand's home register directly.
- **`RegisterAllocator`, `CfgBuilder`**: simple assignments (`x = ...`) are no longer modeled as an implicit read of `x`; copy coalescing and `ElideCopies` now work, and declarations/assignments to register variables take the fast path.
- **`SaveDepthEstimator`**: mirrors the codegen spill decisions (including indirect calls); the stack frame no longer reserves an unused slot when no save-area is required.
- **`FunctionGenerator`**: a tail `return` falls through to the epilogue; `main` emits a single `END`; the bootstrap `JMP __global_init` is emitted only when Nanasm includes/code precede initialization.
- **`DeadAfterUse`**: now populated for all instructions (not only copies) and used by a real assignment fast path (`x = a op b` reuses the dead `a` register when the right operand is complex).

### Fixed
- **`Nantuc C`**: redundant `CASTS` after a constant, same-type copy, integer-returning call, or return of an already canonical value are no longer emitted.
- **`Nantuc C`**: conditions with `==`, `!=`, `<=`, `>=` emit one inverse jump instead of `Jcc + JMP`.
- **`FunctionGenerator`**: duplicate `PUSH`/`POP` for different variables sharing one register are no longer emitted.
- **Tests**: `testhost` no longer aborts in sandboxed environments with `Win32Exception 5`; the test projects disable the parent-process watch (`MSTest.EnableParentProcessQuery=false`).

### Known Limitations
- Function prologues still marshal parameters from the ABI registers `r0..r3` into callee-saved registers because `r0..r3` remain reserved for calls/returns: `int sum(int a, int b) { return a + b; }` compiles to 10 instructions instead of 3. Removing this requires allocating ABI registers and is a separate, larger change.

## [0.34.0] - 2026-12-07

### Added
- **Benchmarks**: Added the `-d` flag (defaults to `false`) to toggle disassembly output in the report.
- **Benchmarks**: Added `Nanasm` benchmarks (core logic should remain unchanged).

### Changed
- **Benchmarks**: Updated `mul` benchmarks for `Python` and `Ruby` to account for their arbitrary-precision multiplication behavior, using a bitmask for number wrapping instead of relying on integer overflow.
- **Benchmarks**: Replaced `sum(arr)` in `Python` with an explicit loop.
- **`Processor`, `MemoryBus`**: Migrated to `TryRead*` and `TryWrite*` methods instead of `Read*`/`Write*` alongside `_ram.UpdateAndReadStatus` methods, resulting in improved performance.
- **`AlignmentFault`**: Error checks are now enabled only in `Debug` builds.

### Removed
- **`MemoryBus`**: Removed `Read*` and `Write*` methods, keeping only the `*UnSafe` implementations.

### Known Limitations
- The code generator emits a significant number of extra instructions to ensure data safety. While data safety remains intact, this severely impacts overall performance.

## [0.33.0] - 2026-12-06

### Added
- Support for string literals `"..."` in expression position: a literal is the address of a static NUL-terminated `char[]` in the data section. `print("hi")`, `char *p = "hi";`, a global `char *msg = "hi";` and `return "hi";` from a function now work.
- `StringLiteralNode` (`C/AST/StringLiteralNode.cs`) - a new AST node whose value is the address of a static `char[]` (previously a string existed only as a list of numeric initializers); `Text` (escapes expanded) + `Length`.
- `StringLiteralPool` (`C/CodeGenerator/StringLiteralPool.cs`) - literal table: an `__str_N` label in `.data`, interning of identical literals (one address for all occurrences, as in C), lazy emission (only literals actually reached by code generation end up in `.data`).
- `Parser.Literals.cs` -> `ParseStringText` - a single escape-expansion point (`\n \t \r \0 \\ \' \" \xNN`) shared by the `char[]` initializer and by expressions; `ParseStringAtom` is called from `ParsePrimaryAtom`.
- `sizeof("abc")` - `(length + 1) * sizeof(char) == 8`.
- `StringLiteralTests` (16 cases): passing to a function, local/global pointer, NUL terminator, `\t`/`\x41` escapes, Cyrillic as a 16-bit code unit, interning, `sizeof`, mutability, `char[]` initializer (local and global), and end-to-end `print("hi")`/`print("Привет")` via `print.nc` and the console port.
- "String literals" section in the compiler README (`README.md`/`README.ru.md`).

### Changed
- String data in `.data` is written as UTF-16LE + a 16-bit NUL, padded to 8 bytes (`"hi"` -> `68 00 69 00 00 00 00 00`), because `char` in Nantuc C is 2 bytes (`S16`); this matches `PortCharEncoding.Utf16`, which `print` uses.
- `char s[] = "..."` (local and global) is decoded through `ParseStringText`; behavior for ASCII is unchanged.
- `ExpressionGenerator` now receives a `StringLiteralPool` in its constructor; `StringLiteralNode` is handled in expression dispatch, in `InferExprTypeSize` (`sizeof`), in `IsExpressionSigned` (pointer -> unsigned) and in `TryResolveExprType` (`"char*"`).
- `FunctionGenerator.DataSection` emits literals after globals: globals -> strings -> pseudo-params for parameters 4+.

### Fixed
- `print("hi")` (and any literal in expression position) failed with `Parser_UnexpectedToken`: `ParsePrimaryAtom` did not handle `TokenType.String`, and strings existed only as a `char s[] = "..."` initializer in `Parser.Declarations.cs`.

### Known Limitations
- Literals are mutable: the VM has no read-only segment and `.data` is ordinary RAM, so `char *p = "hi"; p[0] = 'H';` compiles and runs; `const` is a compile-time guarantee, not memory protection.
- No postfix indexing of arbitrary expressions - `"hi"[0]` does not parse (only `<identifier>[i]` is indexed); use `char *p = "hi"; p[0]`.
- No adjacent literal concatenation (`"a" "b"`) and no interpolation.
- No call-site type checking: `f("hi")` for an `int` parameter also compiles (the address is truncated) - the compiler has no semantic analysis.

## [0.32.0] - 2026-12-06

### Added
- Kernel tests in `tests/Nantuc.Hosting.Tests/Kernel`: processor execution, flags/branches, stack/`CALL`/`RET`, faults, snapshots, checked RAM access, port-bus sector math, device registry ids/slot reuse, and `Dispose` contracts.
- `NanasmEncoderCompatibilityTests`: byte-for-byte parity between the test `ProgramBuilder` and the textual nanasm assembler.

### Changed
- **BREAKING:** Renamed namespace `Nantuc.Kernel.BiosSystem` -> `Nantuc.Kernel.DeviceSystem`.
- **BREAKING:** Renamed namespace `Nantuc.Kernel.ControllersData` -> `Nantuc.Kernel.PortBusSystem`.
- **BREAKING:** Renamed namespace `Nantuc.Kernel.Utilities` -> `Nantuc.Kernel.Managers`.
- **BREAKING:** `Processor(MemoryBus, IPortBus, IProcessorPolicy)` -> `Processor(MemoryBus, PortBus, IProcessorPolicy)`; the processor now depends on the concrete `PortBus`.
- `Device.Run`/`DebugRun` validate their arguments before `GlobalInit`.
- `Device.Step` increments `StepCount` with `Volatile.Write(_stepCounter + 1)` instead of `Interlocked.Increment`.
- `ManagerDevices.Count` is maintained as a live counter; the cached `_isDirty` recount was removed.
- `NativeReadOnlyView.Length` now throws `ObjectDisposedException` after `Dispose`, matching the indexer.
- `Device.TryLoadProgram` now throws `ObjectDisposedException` after `Dispose` instead of returning `false`.
- `Nantuc.Kernel` README (`README.md`/`README.ru.md`) updated for the 0.32.0 API and namespace changes.

### Fixed
- `Processor.CurrentProcessorSnapshot` now reads the 64-bit immediate at `(rIP + 4).AlignUp(8)`, matching `Get64IntData`; previously a snapshot taken with an 8-byte-aligned `rIP` returned the instruction word instead of the immediate.

## [0.31.0] - 2026-12-04

### Added
- Tests for "Writing through dereferencing a cast pointer".
- `ErrorCode.Parser_NestingTooDeep` error for allowed stack overflow, triggered when expression nesting depth is too high.
- `Parser` now checks call nesting depth and throws `Parser_NestingTooDeep` if the limit is reached (current depth constant: 256).
- Pointer-to-pointer support: `int **pp`, `int ***ppp`, and deeper — in declarations (local, parameters, global, `extern`), casts `(int**)`, `sizeof(int**)`, and reads/writes `**pp`/`***ppp`; `&p` for `int *p` yields `int**`.
- `sizeof` for multi-level pointers: `sizeof(*pp) == 8`, `sizeof(**pp) == 4` for `int **pp`, `sizeof(*sp) == sizeof(struct S)` for `struct S *sp`; `sizeof` now supports `&expr`, casts, and function calls.
- Member access via dereference: `(*p).x`, `(*pp)->x`, `(**ppp)->x`.
- `&` operator for non-identifiers: `&*e` (equivalent to `e`), `&arr[i]`, `&obj.f`, `&p->f`.
- `CodeGenUtils.IsPointerTypeName` / `PeelPointer` / `PointerLevel` / `MakePointer` — handling type names like `"int*"`/`"int**"`; `GetSizeForType("int**") == S64`.
- `ExpressionGenerator.GetLValueStepBytes` / `GetIndexedElemStepBytes` — step calculation for `++`/`--`/`+=`/`-=` on an lvalue that is itself a pointer (`(*pp)++`, `pp[i]++`).
- `CastNode.PointerLevel` and `SizeofTypeNode.PointerLevel` replacing `bool IsPointer`; `VarLocation.Type` now stores the base type name without asterisks.
- `PointerTests.Pointer_To_Pointer` (21 positive test cases) and `PointerTests.Pointer_To_Pointer_Requires_Pointer` (2 negative test cases for `**` on a non-pointer): reading/writing `**pp`, `***ppp`, `*pp = q`, arithmetic step size 8, `sizeof(*pp)`/`sizeof(**pp)`, cast `(int**)`, global `int**`, `int**` in parameters and `swap`, `(*pp)->x`, `(*p).x`, `(*pp)++`, `*pp += 1`, `pp[0]++`.

### Changed
- **BREAKING:** Renamed `namespace` from `Nantuc.Compiler.ASM` to `Nantuc.Compiler.Asm`.
- **BREAKING:** Renamed `class` from `Assembler` to `DirectAssembler`.
- **BREAKING:** Renamed the concept `MiniC` to `Nantuc C` to avoid dialect confusion; all `MiniC*` classes renamed to `NantucC*`.
- **BREAKING:** `CastNode(string typeName, bool isPointer, ASTNode operand)` -> `CastNode(string typeName, int pointerLevel, ASTNode operand)`, `SizeofTypeNode(string typeName, bool isPointer)` -> `SizeofTypeNode(string typeName, int pointerLevel)`; `IsPointer` is now a computed property (`PointerLevel > 0`).
- `ExpressionGenerator.PointerOps.cs` — refactored the pointed-type resolver from a `(size, signed)` pair to a C-notation type name:
	- `TryResolveExprType(expr)` -> `"int"`, `"int*"`, `"int**"`, `"S"` (identifiers, `*`, `&`, casts, `p + i`, `arr[i]`, fields, function calls).
	- `TryResolvePointedType(expr)` = the same type minus one `*`, allowing `**p` to unwrap into `*(*p)` without losing type info: for `int **p`, `PointedType == "int*"`, `*p` loads 8 bytes, and `**p` loads 4 bytes.
	- `void*` is dereferenced as a byte only for cast expressions (`*(void*)e`); `void *v; *v` remains a compile error.
- `Parser.Declarations.cs` — `ParseDeclSpec` returns `(type, pointerLevel, prefixConst, ptrConst)` and accepts any number of `*` (with `const` at each level); `DeclaratorShape(type, level)` builds `IsPointer`/`PointedType`; `ParsePointerStars` is reused in `ParseCast`/`ParseSizeofTypeInParens`; updated all call sites (`Parser.TopLevel.cs`, `Parser.Statements.cs`).
- `StatementTypeResolver.cs` — delegated type resolution to the resolver.
- `VariableAccessor.cs` — added `null` guards (defense in depth).
- `ExpressionGenerator.Assignment.cs` — `CheckConstTarget` no longer calls `_varAccessor.*(null)` and now locates the "root pointer" inside complex operands for `DereferenceNode`; added support for chains like `**pp = ...` and `*arr[i] = ...`.
- `Lexer.Operators.cs` — `**` and `!!` are no longer single tokens: in C, these are two consecutive operators (previously prevented parsing `int **p`, `**p`, and `!!x`).
- `ExpressionGenerator.Increment.cs` / `StatementGenerator.CompoundAssignments.cs` — `++`/`--`/`+=`/`-=` for an lvalue pointer now step by `sizeof` the element: `(*pp)++` for `int **pp` advances `int*` by 4 bytes instead of 1.
- `ExpressionGenerator.Sizeof.cs` — `InferExprTypeSize` resolves types via the resolver (`&`, casts, `sizeof`, `p + i`).
- `ExpressionGenerator.Signedness.cs` — casting to a pointer is no longer treated as signed (`(int*)a < (int*)b` performs an unsigned comparison).
- `ExpressionGenerator.MemberAccess.cs` / `StatementTypeResolver.cs` — `TryInferStructTypeFromPointerExpr` strips all pointer levels; `DereferenceNode` in member access is no longer "not implemented".
- Compiler README (`README.md`/`README.ru.md`) — added the "Pointers of Any Depth" section and updated the AST table and pipeline.
- Added support for expressions such as:
	```c
	int x = 0;
	byte *bp = (byte*)&x;
	*bp = 0xFF;
	return x;   // 255
	```
	
	```c
	int x = 0x11223344;
	byte *bp = (byte*)&x;
	*(bp + 1) = 0xAA;
	return x;   // 0x1122AA44
	```

	```c
	int x = 0x12345678;
	return *(byte*)&x; // 120
	```

### Fixed
- `**p`/`***p` failed to compile: `int **p` crashed during declaration parsing, and `**p` failed during pointed-type resolution.
- `(*pp)++`, `pp[i]++`, `*pp += 1` incremented by 1 byte instead of `sizeof(**pp)`, shifting the pointer by 1 byte instead of 4 (or 8 for `int***`).
- `sizeof(*p)` for `int **p` and `sizeof` on non-identifiers (`&x`, casts, function calls) failed to resolve.
- Pointer comparisons after a cast (`(int*)p`) were evaluated as signed.
- Dereferencing a pointer to a struct threw `CodeGen_UnknownTypeSize`; it now emits `CodeGen_DirectStructLoadStore` with the type name.
- `Lexer`: resolved the legacy bug where `**`/`!!` were tokenized as single operators (see "Known Limitations" in version 0.15.0).

### Known Limitations
- Pointer fields in structs (`struct node *next`) are not supported: field declarations only accept simple types, `FieldInfo` does not store pointer levels, and `StructLayout.Resolve` does not handle self-references. Requires a separate pass (8-byte pointer fields, dereferencing chains like `p->next->x`).
- Const levels are not modeled: `IsPointedConst` is a `bool`, so `int const **` and `int * const *` are indistinguishable, and only the root pointer is checked for `**pp`.
- `(*f)()` for a function pointer stored in `void*` remains a compile error (as before) — the language lacks a function pointer type, making it indistinguishable from `void*`.
- Multidimensional arrays and non-identifier indexing (`((p+1)[0])`) are out of scope.
- `*(func())` — `FunctionCallNode` operands are not unwrapped.
- Compound assignments (`*ptr op= rv`, `arr[i] op= rv`, `obj.f op= rv`) in statement position bypass `CheckConstTarget` because `StatementGenerator.CompoundAssignments.GenerateCompoundAssignment` does not invoke it.

## [0.30.0] - 2026-12-03

### Added
- Private method `BiosStatus Processor.Get64IntData(out ulong data)`
- Finalizer for `NativeMemoryBuffer`
- `[MethodImpl(MethodImplOptions.AggressiveInlining)]` attribute for memory read methods in `MemoryBus` and `NativeMemoryBuffer`

### Changed
- `Processor` no longer uses `ReadIntXXLEUnSafe` in `Step`, replaced with the safe `ReadIntXXLE` method
- `BiosStatus Processor.CanRead64IntDataInst()` and `ulong Processor.Get64IntData()` replaced with `BiosStatus Processor.Get64IntData(out ulong data)`
- `Device` split into 5 `partial` files
- Fully completed:
  - Snapshots no longer throw: `TryPeek*` + guard on `OpCodeExtension.LastValue`
  - `LaunchProgram` resets `_faultData`
  - `HasNeed64IntData` includes `JA`/`JB`, 13 opcodes total
  - `FaultData` no longer goes stale: `ipBefore`, `_lastFaultData = 0` after latching
  - `InstructionPointer` = address of the faulting instruction (`ipBefore`)
  - Queue flag race condition fixed: flag is cleared before draining and restored if the queue is not empty
  - Added `OF`, `JG`/`JL` account for overflow, `JA`/`JB` are named predicates
  - `ManagerDevices` migrated to a dictionary, throws `ObjectDisposedException` after `Dispose`, idempotent `Dispose` under `Lock`
  - `TryAddDevice(null)` -> `ArgumentNullException`
  - `device` is disposed on any failure (contract is now symmetric)
  - `_stepCounter` updated via `Interlocked.Increment`/`Read`
  - `FindEntry` is now O(1) via dictionary
- Partially completed:
  - `CurrentBiosStatus` renamed to `FetchStatus`, side effects removed; "fetch status, not last fault" semantics preserved (documented)
  - `NativeMemoryBuffer.LoadProgram` now throws `ObjectDisposedException`, `IsDisposed` is accurate; `Read*`/`Write*`/indexer after `Dispose` still cause UB, `Clear` silently skips
  - Finalizer and idempotency are implemented, but `Device.Dispose` does not wait for `Run` to finish on another thread (use-after-free) - kept in item #1 of the new README
  - `_scope` check added to `Device.Dispose`; other methods throw `NullReferenceException` after `Dispose` (see new item #3)
  - `Run`/`DebugRun`/`BatchStep` validate negative arguments, but after `GlobalInit` (processor remains running); new item #30
  - `onStep` contract documented as "before step", code unchanged
  - XML docs for `Device.Run`/`BreakPointerLaunchDevice`/`Dispose` cleaned up; `ManagerDevices.TryAddDevice` is still incomplete (missing `<param>` tags for `name`/`sector`/`id`, `<returns>`)
  - `WakeProcessor` documented as "any address within the sector"
  - (`Reset`) - `_stackBase` is reset; race condition between `Reset` and `Enqueue*` remains
  - `Step` offloaded (`CommandFetch`), though dispatch is still large
  - Unused `using` directives removed; typos (`adress`) and inconsistent `default` statuses in `LOAD`/`STORE` remain
- Planned:
  - Unified `Volatile`/`Interlocked` usage for `_isRunning`/`_isSleeping`/`_faultData` (documented only).

### Removed
- Private methods `BiosStatus Processor.CanRead64IntDataInst()` and `ulong Processor.Get64IntData()`
- Public method `Processor.GetRegValue`

## [0.29.0] - 2026-12-01

### Added
- `AssemblerParser.TryAddStringData`: support for `\xNN` escape sequences.
- `AssemblerParser.TryAddIntegerData`: support for the `.quad <label>` directive.
- `CheckConstTarget`: added validation support for `MemberAccessNode`.
- Added struct `public readonly record struct DataRelocation(int Offset, string Label);` in `Nantuc.Compiler.Asm.Base`.

### Changed
- Replaced `Stopwatch.StartNew` with `Stopwatch.GetTimestamp` in `Device.Run` and `AsyncDevice.Run`, eliminating `Stopwatch` object allocations.
- Resolved TODO tasks for `Compiler`:
	- `&&` and `||` comparisons no longer generate a redundant `MOV`.
	- `Nantuc C` structs now include `bool IsConst` and `bool IsPointedConst`.
	- Added a roadmap for `AST` nodes in `ASTNode.cs` (describes only what nodes exist and their responsibilities without exposing internal implementation details).
	- Removed dead code.
	- `AssemblerParser` now recognizes labels for `Load`/`Store` instructions.
- **BREAKING:**
	- Changed contract:
	```csharp
	public abstract void EmitData(string nameData, byte[] data, IReadOnlyList<DataRelocation> relocations);
	public void EmitData(string nameData, byte[] data) => EmitData(nameData, data, []);
	```
	- `public void EmitData(string nameData, byte[] data)` is no longer abstract.
- `IRAssembler`: replaced the padding buffer with a dynamic one with a maximum size of `64`.
- `DiagnosticData Of(string? value)` now returns the string `"null"` when `value = null`.
- `public static DiagnosticData Of<T>(T? value) where T : struct, IBinaryNumber<T>` now returns the string `"null"` when `value = null`.
- `CompileTestBase` now verifies for every test that IR and Direct compilation produce identical bytecode.

### Fixed
- `const` qualifier: fixed parsing in `extern` declarations.
- `AssemblerParser`: `;` characters inside string literals are no longer stripped as comments.
- `AssemblerParser`: resolved contract desynchronization when parsing numeric operands and labels (switched to unified `TryParseNumber` / `TryParseNumberOperand` in `FormatLDI`, `FormatJumpType`, and `FormatLOAD_STORE` instead of the `IsNumber`/`ParseNumber` pair; parsing errors now properly result in `Asm_InvalidInstruction` without throwing `FormatException`/`OverflowException`).
- `IRAssembler.EmitInstruction64WithLabel`: added a missing `HasNeed64IntData` check.

## [0.28.0] - 2026-11-30

### Added
- `OptimizationIdExtension` provides extension methods for `OptimizationId`: `WithIRPrefix()`, `WithRule()`, `WithASTNodePrefix()`.

### Removed
- **BREAKING:** All built-in AST and IR optimization rule implementations (optimization contracts and runner algorithms remain unchanged).
- **BREAKING:** `ASTOptimizerExtension` and `IROptimizerExtension` classes.


## [0.27.2] - 2026-11-29

### Added
- `git-commit-changelog.cs`: `dotnet script` for releases and metrics
- `git-commit-changelog.sh`: execute `git-commit-changelog.cs`

## [0.27.1] - 2026-11-28

### Added
- **GitHub Action:** Added `deploy-gh-pages.yml` workflow to automate publishing `Nantuc.Samples.InWeb` as a static page, demonstrating full **Wasm AoT** compatibility.

### Changed
- Migrated `Snake.razor` to `AsyncDeviceContext` and set `<WasmEnableThreads>false</WasmEnableThreads>`.

## [0.27.0] - 2026-11-28

### Added
- New `OpCode` entries: `JA` and `JB` for unsigned comparison and conditional jump (appended to the end of the `enum` to maintain backwards compatibility)
- `Processor`: new instructions `InstructionJA` and `InstructionJB`
- `ExpressionGenerator.Signedness.cs`: `IsExpressionSigned` method to determine expression signedness for literals, identifiers, array indexing, dereferencing, field access, `sizeof`, `&`, function calls, unary/binary operators, `++/--`, assignments, and type casts (following usual arithmetic conversions: binary arithmetic results are unsigned if at least one operand is unsigned)
- Unsigned comparison support in the C code generator: `<`, `>`, `<=`, and `>=` now emit `JB`/`JA` instead of `JL`/`JG` when operands are unsigned (or pointers)

### Changed
- Corresponding updates in `OpCodeExtension`
- `ExpressionGenerator.Conditions.cs`: added `isUnsigned` parameter to `GenerateComparisonJump`; `<`, `>`, `<=`, and `>=` branches now switch between `JB`/`JA` and `JL`/`JG`
- `ExpressionGenerator.Binary.cs`: `GenerateComparisonAsValue` now determines operand signedness and passes the flag to `GenerateComparisonJump`
- `>`, `<=`, and `>=` comparisons now emit a **single** conditional branch + `JMP` (`JA`/`JG` instead of a `JL` + `JZ` pair): reduces size by 4–8 bytes and improves branch predictor performance (aligned with bitwise `&` comments in `Processor.ControlFlow.cs`)
- `==`/`!=` remain unchanged - they still use `JZ`/`JNZ` as signedness does not affect equality checks

### Fixed
- C code with unsigned types (`uint`, `ulong`, `ushort`, `byte`) and pointers now compares properly across all contexts (`if`, `while`, `for`, and value expressions)

## [0.26.0] - 2026-11-27

### Changed
- `Device` now includes a private container for `Processor`, `MemoryBus`, and `ManualResetEventSlim`: `DeviceScope` with a safer `Dispose` implementation; after `Dispose`, `Processor`, `MemoryBus`, and `ManualResetEventSlim` are set to `null`.
- `AsyncDevice` now uses `AsyncDeviceScope`, an exact copy of `DeviceScope`.

## [0.25.1] - 2026-11-26 [HOT FIX]

### Changed
- Reverted `JL` and `JG` behavior to their previous state

## [0.25.0] - 2026-11-26

### Added
- Private method in `Device` and an asynchronous version; `GlobalInit` is needed for synchronizing initialization methods in `Debug`, `Step`, and `Run`
- Added file `AsyncDevice.cs`; `AsyncDevice`: full functional copy of `Device` from `Kernel`, fully asynchronous
- Added file `AsyncDeviceContext.cs`; `AsyncDeviceContext`: full functional copy of `DeviceContext` including most extension methods
- Added file `AsyncDeviceExtension.cs`; fully replicates the API methods `GetRamAsNewArray`, `CopyRamTo`, `TryCopyRamTo`, and `ReadRam<T>`; adds extension API:
	- `ManagerDevices`:
		- `AsyncDevice CreateAsyncDevice(RamSize, IProcessorPolicy)` - analogous to the native `ManagerDevices.CreateDevice`
	- `Emulator`:
		- `AsyncDeviceContext? GetAsyncDeviceContext(int)` - analogous to the native `Emulator.GetDeviceContext`
		- `bool TryGetAsyncDeviceContext(int, out AsyncDeviceContext?)` - analogous to the native `Emulator.TryGetDeviceContext`
		- `int RegisterAsyncDevice(DeviceSpec, uint)` - analogous to the native `Emulator.RegisterDevice`
		- `IdState TryRegisterAsyncDevice(DeviceSpec, uint, out int)` - analogous to the native `Emulator.TryRegisterDevice`
- Added file `ReusableWakeSignal.cs`; `ReusableWakeSignal` component for `AsyncDevice` operation in an asynchronous environment, uses only `AsyncDevice`
- `Async*` variations for `RunAndKeep`, `RunOnce`, `RunAndCleanup`, and a new class `AsyncRunOutcome`
- Tests for standard libraries
- Tests for determinism of asynchronous and synchronous VMs
- Tests for asynchronous VM sleep functionality
- Tests for restarting the VM after stopping (verifying that each run resets all states)
- Added `CarryFlagSet`: Occupies the 3rd bit (`4UL`) in the flags register `rFL`.

### Changed
- `DiagnosticResult.ToString()` explicitly overridden with format `"[{(int)ErrorCode}] {Message}"` to eliminate reflection
- `ProcessorSnapshot.ToString()` explicitly overridden, no longer uses `enum.ToString()`
- `DecodeInstructionResult.ToString()` explicitly overridden, no longer uses `enum.ToString()`
- Rewritten `InstructionCMP`: Now it explicitly calculates the unsigned condition `v1 < v2` and passes it to `SetFlags` as `carryFlag`. This ensures that when `0 - 0xFFFFFFFFFFFFFFFF`, the carry flag will be set to 1.
- Updated `InstructionTEST`: Explicitly passes 0UL for the carry flag, since logical operations (`AND`) do not generate a carry (according to `x86`/`ARM` standards).

### Fixed
- Fixed `InstructionJL`: Now checks `CarryFlagSet` instead of `NegativeFlagSet`, making it a correct "Jump if Below" instruction for unsigned numbers.
- Fixed `InstructionJG`: Now checks `!CarryFlagSet & !ZeroFlagSet` (the classic "Jump if Above" condition for unsigned numbers)

## [0.24.0] - 2026-11-26

### Added
- `ThrowIfDisposed` to `Device`
- Disposal checks to execution and program-loading methods (!no checks for `Step` or an already running device!)
- Factory method `Device CreateDevice(RamSize, IProcessorPolicy)` to `ManagerDevices`
- Thread-safe `Dispose` implementation to `ManagerDevices` using the `Volatile` class

### Changed
- Refactored the `PortBus` class: replaced its 6 fields with properties that return bit-shift results
- Slightly rewrote the condition in `Device.LoadProgram` and `Device.TryLoadProgram` for a safer and more predictable behavior
- **BREAKING:** Renamed namespace `Nantuc.Kernel.Utilies` (`Utilies` -> `Managers`)
- **BREAKING:** Renamed method `EmulatorUnsafeExtension.GetRawEmulator` (`GetRawEmulator` -> `GetRawManagerDevices`)
- **BREAKING:** Replaced the primary constructor `ManagerDevices(PortBus)` with `ManagerDevices(PortSize, DevicePortSize)` in `ManagerDevices`
- **BREAKING:** Fixed a typo in the class name `VmPojectUnsafeExtension` -> `VmProjectUnsafeExtension`

### Removed
- Private `PortBus` field in `Device`
- **BREAKING:** `Emulator.cs` file and the `Emulator` class

### Fixed
- `ManagerDevices.Count`: `_isDirty` flag was not reset back to `false` after recalculation

## [0.23.0] - 2026-11-25

### Added
- Static property `FrozenSet<ErrorCode> ErrorCodesValidateTable { get; }` to `DiagnosticsCompilerExtension`

### Changed
- **BREAKING:** Added parameters to `RunAndCleanup` and `RunOnce` to keep their signatures consistent with `RunAndKeep`
- Rewrote `Nantuc.Samples.Scratch` to use safer and more concise code
- Replaced `Enum.GetValues()` in `DiagnosticsCompilerExtension` with an explicit `FrozenSet<ErrorCode> = [...]` collection

### Removed
- **BREAKING:** Removed `LoggingFaultPolicyMinimal` class (dead and legacy code)


## [0.22.0] - 2026-11-24

### Added
- `Nantuc.Samples.InWeb` module to the samples

## [0.21.0] - 2026-11-24

### Changed
- Replaced `AsmLanguageDefinition.MnemonicMap` generation from manual `["OpCode"] = OpCode` entries with static generators (removed `Dictionary` allocation)

### Removed
- **BREAKING:** `CodeGenUtils.GetAlignment` method
- **BREAKING:** `GlobalMemoryManager.AllocatePseudoGlobals` method
- **BREAKING:** `GlobalMemoryManager.TryGetAddress` method
- **BREAKING:** `VariableAccessor.GetVariableSize` method

## [0.20.0] - 2026-11-23

### Added
- `IdStateExtension`: added `string AsText` extension property for `IdState`, consistent with other `enum` types

### Changed
- **BREAKING:** `OpCodeExtension.cs`: replaced `OpName()` method with `AsText` property
- **BREAKING:** `OpCodeSizeExtension.cs`: replaced `SizeName()` method with `AsText` property
- **BREAKING:** `RegTypeExtension.cs`: replaced `RegName()` method with `AsText` property
- **BREAKING:** `BiosStatusExtension.cs`: replaced `StatusName()` method with `AsText` property
- **BREAKING:** moved `ProcessorSnapshot` to `Nantuc.Common`
- minor non-functional code cleanups

### Removed
- **BREAKING:** removed unused `AlignUpArithmetic` method from `AlignmentExtensions` (dead code)

## [0.19.0] - 2026-11-23

### Added
- static `*Extension` classes for `OpCode`, `OpCodeSize`, `RegType`, and `BiosStatus`

### Removed
- **BREAKING:** `extension` methods from `Compiler` for `OpCode`, `OpCodeSize`, `RegType`, and `BiosStatus`

## [0.18.0] - 2026-11-23

### Added
- `Device.cs` `Step` method - step-by-step execution in non-debug mode
- `Device.cs` `BatchStep(int)` method - batch step-by-step execution in non-debug mode
- `DeviceContext.cs` `Step` method - step-by-step execution in non-debug mode
- `DeviceContext.cs` `BatchStep(int)` method - batch step-by-step execution in non-debug mode

### Changed
- **BREAKING:** `Device.cs` renamed `NextStepProcessorCount` -> `BatchStepDebug`
- **BREAKING:** `Device.cs` renamed `NextStepProcessor` -> `StepDebug`
- **BREAKING:** `DeviceContext.cs` renamed `SingleStep` -> `StepDebug`
- **BREAKING:** `DeviceContext.cs` renamed `MultiStep` -> `BatchStepDebug`
- standardized step logic into a single `Device.Step()` method

## [0.17.0] - 2026-11-19

### Added
- Added a brief summary of tests to the metrics section

### Changed
- Reworked the register allocation algorithm
- Removed redundant `mov` emissions in the code generator

## [0.16.3] - 2026-11-18

### Added
- Groundwork for an improved register allocator

### Changed
- Replaced all `DiagnosticData` factory calls with explicit `DiagnosticData.Of` calls, and removed all implicit constructors for the struct

### Fixed
- Fixed the output of `ErrorCode.Parser_ExpectedToken` (`"Expected '{0}', got '{1}' at {2}:{3}"`) so that information is now formatted correctly

## [0.16.2] - 2026-11-18

### Added
- support for type casts like `(byte)300` in the compiler

## [0.16.1] - 2026-11-16

### Added
- Added borders to Snake and reduced input delay

### Fixed
- `Nantuc.CLI` is now invoked via `nantuc` instead of `nantuc.cli`

## [0.16.0] - 2026-11-15

### Changed
- `Processor` was split into 12 partial files by subsystem (flags, memory, arithmetic, control flow, stack, ports, interrupts, snapshot, faults). Method bodies were not changed - the refactoring is purely structural. `MaskOf`/`SignExtend` were moved into `InstructionHelpers`. Dead code `SetStatusNotSupportedOpCode` was removed.
- **BREAKING:** moved to `IR/Emitter`. `IRAssembler` was split into 3 partial files: `.cs` (public API + `MarkLabel` / `Emit*` / `GetItems`), `.Layout.cs` (first pass - computing label addresses and section sizes), `.Emit.cs` (second pass - byte emission).
  - `Build()` (~90 lines, two nested `switch` statements with manual offset/alignment) was decomposed into `ComputeLabelAddresses()` (pass 1) + `EmitItem(...)` (pass 2). `Build()` itself is 15 lines with a clear "layout -> emit" structure.
  - Duplicated alignment logic was extracted into shared helpers `Align(offset, alignment)` and `AdvanceInstructionOffset(instr, offset)` - a single point for both passes. Changing alignment (e.g., a 16-byte boundary for SSE-like instructions in the future) becomes one edit instead of two.
  - `EmitItem` was decomposed by item type: `EmitInstructionItem` (flat, with an early `return` when `!HasImmediate && !IsJump` instead of two nested `if`s), `EmitDataItem`, `PadTo`. Jump label resolution - `ResolveJumpTarget`.
  - Padding buffer `new byte[7]` (heap allocation on every `Build()`) -> `stackalloc byte[7]` (zero-alloc). The size 7 is calculated for alignment ≤ 8 - all current `EmitData` calls use 1 or 8. The latent limitation is preserved (see "Known Limitations").
- **BREAKING:** moved to `Asm/Parser`. **`AssemblerParser`** was split into 5 partial files: `.cs` (API + fields), `.Lexing.cs` (strings, comments, sections), `.Instructions.cs` (`ParseInstruction` + `Format*`), `.DataSection.cs` (data directives), `.Numbers.cs` (numeric and register helpers). `_regMap` / `_opMap` (85 lines of manually maintained dictionaries) were moved to `AsmLanguageDefinition.MnemonicMap` / `RegisterMap` - a single source of truth with `FrozenSet` for regexes. `ProcessLines` (70 lines) was decomposed into `ProcessSectionDirective` / `ProcessDataLine` / `ProcessCodeLine`. `Format*` methods use a shared `RequireOperands` instead of 3× repetition of `if (tokens.Length < N) Throw`. The dead line `line.IndexOf(';')` was removed (the `;` delimiter is already consumed by `Split`). The typo `FormateLOAD_IND__STORE_IND` -> `FormatLOAD_IND_STORE_IND` was fixed.

## [0.15.0] - 2026-11-15

### Added
- `SaveDepthEstimator` - max-depth estimation for `ExpressionSaveDepth` moved out of `FunctionContext` into a separate static class (`Estimate(ASTNode?)`).
- `VariableLayoutBuilder` - variable layout (size, register/stack, signedness) moved out of `FunctionContext`.
- `LocalVarCollector` - collection of local variables over the function body moved out of `FunctionGenerator` (`Collect(BlockNode)`).
- `ConstantEvaluator` - constant folding in initializers moved out of `FunctionGenerator`.
- `VariableAccessAnalyzer` - both AST walkers from `RegisterAllocator` (`CollectAddressTakenVars`, `CollectVarEvents`).
- `GreedyGraphColorer` - greedy interference graph coloring moved out of `RegisterAllocator` (`Color(graph, availableRegs)`).
- `WordRegexBuilder` - shared builder of the `\b(...)\b` pattern from `FrozenSet<string>`; used by `NantucCLanguageDefinition` and `AsmLanguageDefinition`.
- `LanguageDefinitionDriftTests` - regression tests for consistency between `Regex` and `FrozenSet` in language definitions, including for the historical bug with `"new"`.
- Automated code metrics collection for all modules.

### Changed
- **BREAKING:** types `Lexer`, `Token`, `TokenType`, `TokenTypeExtension` moved to `Nantuc.Compiler.C.Lexer`.
- **BREAKING:** `FunctionContext`, `SaveDepthEstimator`, `VariableLayoutBuilder` moved to `Nantuc.Compiler.C.CodeGenerator.FunctionCtx`.
- **BREAKING:** `FunctionGenerator`, `LocalVarCollector`, `ConstantEvaluator` moved to `Nantuc.Compiler.C.CodeGenerator.FunctionGen`.
- **BREAKING:** `RegisterAllocator`, `VariableAccessAnalyzer`, `GreedyGraphColorer`, `RegisterAllocationResult` moved to `Nantuc.Compiler.C.CodeGenerator.RegistersAlloc`.
- **BREAKING:** `NantucCLanguageDefinition.GetKeywordRegex()` replaced with the `KeywordRegex` property.
- **BREAKING:** in `AsmLanguageDefinition`, `GetMnemonicRegex()` / `GetRegisterRegex()` replaced with the `MnemonicRegex` / `RegisterRegex` properties; `Mnemonics` / `Registers` are now `FrozenSet<string>` properties instead of `public static readonly` fields.
- `Lexer` split into 4 partial files: `.cs`, `.Trivia.cs`, `.Literals.cs`, `.Operators.cs`; `ReadOperator` converted to table-driven parsing (`Operators` is an array, order = precedence); 13 repetitions of `_position++; _column++;` eliminated via `Advance()` / `AdvanceTrackingLine()`.
- `FunctionContext.ComputeMaxBinaryDepth` - magic `+1`s replaced with the named constant `SaveSlot`; nested `Math.Max(a, Math.Max(b, c))` replaced with `Max(a, b, c)`; complex cases (`Assignment`, `FunctionCall`, `IndirectCall`) moved into named methods with comments.
- `FunctionContext.Create` split into 5 phases: `CollectVariables` -> `BuildVarNodeMap` -> `AllocateRegisters` -> `BuildVarMap` -> `ConfigureReturnInfo`; duplicates of `IsSigned` and `ContainsKey(type)` moved into `ComputeIsSigned` / `CanUseRegister`.
- `FunctionGenerator` split into 4 partial files: `.cs`, `.DataSection.cs`, `.Prologue.cs`, `.Epilogue.cs`; `GenerateFunction` decomposed into `EmitPrologue` -> `GenerateBlock` -> `EmitEpilogue`; parameter marshalling - `EmitRegisterParam` / `EmitStackParam`; `ErrorReporter` changed to the `_erRep` field.
- `RegisterAllocator` split into 2 partial files: `.cs`, `.Interference.cs`; `BuildInterferenceGraph` decomposed into `ComputeLiveRanges` + `Overlaps`; `AddDef` + `AddUse` merged into `AddEvent`.
- `NantucCLanguageDefinition` - `KeywordRegex` is built from `Keywords` via `WordRegexBuilder`; `[GeneratedRegex]` and the hardcoded `KeywordPattern` removed.
- `AsmLanguageDefinition` - aligned with the form of `NantucCLanguageDefinition`: property getters, `XxxRegex` naming, `WordRegexBuilder`; static constructor removed.

### Removed
- `FunctionGenerator.EvaluateConstant(ASTNode)` - overload without `structTable`, no calls (dead code).
- `NantucCLanguageDefinition.[GeneratedRegex]` + `KeywordPattern` - source of the drift bug.
- Duplication of `allVars` ↔ `allVarNodes` in `FunctionContext.Create`.

### Fixed
- `NantucCLanguageDefinition`: `"new"` was present in `KeywordPattern` but absent from `Keywords`; this caused a discrepancy between `Lexer` (which uses `Keywords`) and external tooling (which used `GetKeywordRegex()`). Now `KeywordRegex` is built from `Keywords` - drift is impossible as a class of error.
- `FunctionGenerator.GenerateGlobalInit`: `dummyCtx.VarMap` was `null!`; a global initializer of the form `int x = y;` would cause a `NullReferenceException` in `VariableAccessor.LoadToRegister`. Now `VarMap = []`.

### Known limitations
- `VariableAccessAnalyzer.CollectVarEvents` does not traverse `LValue` and `IndexExpr` in `AssignmentNode`: `i` in `arr[i] = v`, `p` in `*p = v`, `obj` in `obj.f = v` are not marked as `use`. This may lead to suboptimal, but not incorrect in practice, coloring. Separate PR with regression tests.
- `Lexer`: unpaired `**` and `!!` are tokenized as a single operator (non-standard for C); `SkipBlockComment` / `ReadString` / `ReadChar` do not report an error on an unterminated comment/literal.

## [0.14.1] - 2026-11-15

### Changed
- **BREAKING:** `ExpressionGenerator`, `StatementGenerator`, and `Parser` have been split into smaller `partial` files, given their own namespaces, readability has been improved, and dead code has been removed.

## [0.14.0] - 2026-11-14

### Added
- new opcodes added to the end of the `enum` - `CASTS` and `CASTZ`
- new opcodes added to the assembler parser
- the compiler now uses casts to simulate overflow of `Int8`, `Int16`, `Int32` and their `UInt*` versions
- new tests for the compiler

### Changed
- `Lisr<FieldInfo>` replaced with `Dictionary<string, FieldInfo>` in the `StructLayout` class
- **BREAKING:** renamed `ThrowCompiler` -> `ErrorReporter`
- **BREAKING:** renamed `Optimizators` -> `Optimizations`

## [0.13.2] - 2026-11-13

### Added
- new property `TimeSpan SleepWaitTimeout { get; }` with a default value of `TimeSpan.FromMilliseconds(15);` on the `IProcessorPolicy` interface

### Fixed
- fixed DoS and OOB vulnerabilities in the VM, but it has become slower

## [0.13.1] - 2026-11-12

### Fixed
- A bug that caused `a < b << c;` not to be parsed (leaving `<< c;` behind)

## [0.13.0] - 2026-11-12

### Added
- a new method in the `IProcessorPolicy` interface - `bool AllowUnsafeOpCodes { get; }` - permission for the processor to use unsafe opcodes due to security issues
- the condition blocks themselves for `*_UNSAFE` instructions
- a new structure `readonly record struct DiagnosticResult(string Message, ErrorCode ErrorCode)` for error diagnostics

### Changed
- **BREAKING:** name `IProcessorFaultPolicy` => `IProcessorPolicy`
- **BREAKING:** the `Errors` properties for compilation results have been changed; they now return not only the finished string but also, where possible, an `ErrorCode` - if they cannot return a specific one, they return `ErrorCode.NotImplemented`
- fixed a bug that caused the `LOAD_UNSAFE` and `STORE_UNSAFE` instructions to be replaced with their safe variants

### Documentation
- documentation synchronized with the code

## [0.12.0] - 2026-11-10

### Changed
- **BREAKING:** renamed class `ILAssembler` -> `IRAssembler`
- **BREAKING:** renamed types `Peephole*` -> `IR*`
- refactored the `RamFileService` class; it now better emulates a real file system but is still considered a Mock class

### Added
- `CompilerOptimizerExtension` class - allows extracting IR and AST optimizers from `CompilerOptimizer` from the `Nantuc.Compiler` layer
- added RAM and register dump flags for the CLI `run` command
- `try - finally` block for `DeviceContext.Run` and `DeviceContext.DebugRun` to correctly return from the running state to the non-running state

## [0.11.0] - 2026-11-09

### Added
- `ROADMAP.md`
- benchmarks comparing `Nantuc Nantuc C` and `Nantuc VM` against other languages and their computation speed

## [0.10.0] - 2026-11-08

### Added
- new methods for copying RAM in `Nantuc VM`
- new class for static bytecode analysis - `Bytecode/BytecodeExtension.cs`
- all `NuGet` packages now have their own `README.md` files

### Changed
- **BREAKING:** class `CompilerExtension` renamed to `DiagnosticsCompilerExtension`
- **BREAKING:** `namespace` `Compiler` renamed to `Diagnostics`

### Documentation
- added sections about `Bytecode/BytecodeExtension.cs`
- synchronized sections about `Diagnostics/DiagnosticsCompilerExtension.cs`
- synchronized sections about `DeviceCtx/DeviceContextExtensions.cs`

## [0.9.0] - 2026-11-08

### Added
- added new module `Nantuc.CLI`
- added new tests `Nantuc.CLI.Tests`

### Documentation
- Updated root `README.md` and its localization
- Added new `README.md` for `Nantuc.CLI`

## [0.8.3] - 2026-11-05

### Added
- new std libraries in `Nantuc.Hosting.Extensions.StdLibraries.Libraries`: `imath`, `bitops`, `ovf`
- added a test for the allocator from `std`
- 
### Changed
- **BREAKING:** the `ITimerSimulationResult` interface has been replaced with `readonly record struct TimeSimulationResult(TimeSpan Elapsed, long Steps)`; all places with the old semantics have been replaced with the new one

### Documentation 
- Updated the root `README.md` and its localization; it has become smaller

## [0.8.2] - 2026-11-04

### Changed
- Repository split into `src/`, `tests/`, `samples/`, `benchmarks/`.
- Solution file rebuilt for the new layout.
- `ProjectReference` relative paths updated after project moves.

## [0.8.1] - 2026-11-04

### Changed
- Configured packaging and publishing of NuGet packages via GitHub Actions.
- No code changes.

## [0.8.0] - 2026-11-04

### Added
- new `ErrorCode` - `Parser_IncludeNotFound = 1209`,
- added corresponding entries in `error-codes.md`
- added a corresponding entry in `DefaultErrorMessageProvider`
- added new cases in [`Nantuc.Benchmarks/SourceCasesNantucC.cs`](Nantuc.Benchmarks/SourceCasesNantucC.cs)
- source files for the benchmarks are located in a separate file [`Nantuc.Benchmarks/SourceCasesNantucC.cs`](Nantuc.Benchmarks/SourceCasesNantucC.cs)
- added a new project [`Nantuc.Benchmarks.BenchmarkDotNet`](Nantuc.Benchmarks.BenchmarkDotNet) - a project using the `BenchmarkDotNet` framework

### Changed
- **BREAKING:** all namespaces of the form `Nantuc.Kernel.*` and the corresponding projects have been changed; the `*.Kernel.*` insertions have been removed. For all except `Nantuc.Kernel`

## [0.7.4] - 2026-11-01

### Added
- **Debugger** in `Nantuc.Hosting.Extensions.Debugging`:
	- `Debugger` - step-by-step execution on top of `DeviceContext`: `Step`/`StepOver`/`StepOut`/`Continue`/`ContinueTo`/`RunToEnd`, breakpoints (`AddBreakpoint`/`RemoveBreakpoint`/`ClearBreakpoints`/`HasBreakpoint`), `RequestStop()` (the only thread-safe method - `volatile bool`), `Wake()` from `HALT` (via `ctx.Resume()`), RAM reads (`ReadRam`/`CopyRamTo`/`ReadByte`/`ReadUInt16`/`ReadUInt32`/`ReadUInt64`/`ReadChar`/`ReadCString`), disassembly (`CurrentInstruction`/`DisassembleAt`/`DisassembleProgram` via `StringDisassembler`), best-effort call stack (`GetCallStack`), `Stopped` event. Does not use `AsRawDevice`/`unsafe` - only the public `DeviceContext` API (`RunStepMode`/`StepDebug`/`GetRegistersSnapshot`/`NativeReadOnlyBuffer`).
	- `DebugStop` (`readonly record struct`) - `Reason` + `InstructionPointer` + `StepCount` + `ProcessorSnapshot` + `ProcessorFault`; property `IsTerminal` (`Completed || Faulted || Error`).
	- `DebugStopReason` (`enum`) - `None`/`StepComplete`/`Breakpoint`/`Completed`/`Faulted`/`Sleeping`/`StepLimit`/`UserStop`/`Error`.
	- `CallStackFrame` (`readonly record struct`) - `Index` + `ReturnAddress` + `StackAddress` (best-effort: scanning `[rSP, RamSize)` for 8-byte values within the code range; the VM does not store a frame pointer).
- New properties on `ProcessorSnapshot` (needed by the debugger for `DebugStop.Snapshot` and `CurrentInstruction`):
	- `uint RawInstruction { get; }` - raw instruction word at the current `rIP`
	- `ulong DataByInstruction { get; }` - 64-bit immediate that came with the instruction
	- `BiosStatus FetchStatus { get; }` - status at the time of the snapshot
	- `ulong DataFault { get; }` - `DataByInstruction` if `FetchStatus != Success`, otherwise `0`
	- `OpCode OpCode { get; }` - decoded opcode from `RawInstruction`
	- `RegType FirstRegister { get; }` - decoded `Reg1`
	- `RegType SecondRegister { get; }` - decoded `Reg2`
	- `OpCodeSize DataSizeCode { get; }` - decoded `OpCodeSize` (meaningful for `LOAD`/`STORE`/`*_IND`)
- added file [`docs/error-code.md`](docs/error-code.md) with a table "code -> arguments -> template"
- added an approximate translation for the documentation; the Russian documentation remains - just add `*.ru.*` before `*.md`


### Changed
- **BREAKING:** `ProcessorReader` class renamed to `ProcessorSnapshot`
- **BREAKING:** `INativeReadOnlyBuffer` interface renamed to `IReadOnlyNativeBuffer`
- Obtaining `ProcessorSnapshot` from `Processor` has been changed internally in accordance with the new properties (`RawInstruction` is read from `rIP`, `OpCode`/`FirstRegister`/`SecondRegister`/`DataSizeCode` - via `InstructionDecoder.DecodeRawInstToEnums`, `DataByInstruction` - from `_lastFaultData`/immediate, `DataFault` - only when `FetchStatus != Success`)
- Caching and `IsDirty` marking for `ManagerDevices`; the `Count` value is cached, and if changes occur the system recalculates everything again


### Fixed
- closed all TODOs in module READMEs:
	- `Kernel.Common` - broken `</summary` in `DevicePortSize.B64/B128/B256`, outdated `<remarks>` on `InstructionDecoder.HasNeed64IntData`
	- `Kernel.Contracts` - `ProcessorSnapshot.GetArr` throws `ArgumentException` when `span.Length != 32` (previously `IndexOutOfRangeException`/silent zeros), XML on `IReadOnlyLogOptimization.GetLogs`
	- `Kernel.Diagnostics` - XML on `IErrorMessageProvider.GetMessage`/`TryGetTemplate`
	- `Kernel` - `Device.Dispose` frees `_wakeSignal` (previously a leak)
- `Device.Dispose` now frees `_wakeSignal`
- desynchronization in README files

### Removed
- class `BenchmarkOptimizer` from the `Nantuc.Benchmarks` module


## [0.7.3] - 2026-10-31

### Added
- Methods `Pause()` and `Resume()` for `DeviceContext` - they simply make the processor sleep.
- File [`docs/bytecode.md`](docs/bytecode.md) - bytecode specification.
- File [`docs/METRICS.md`](docs/METRICS.md) - code metrics.
- The compiler distinguishes taking a function pointer from calling it; pointer arrays have been fixed.

### Changed
- **BREAKING:** `ProcessorSnapshot` is now a `readonly struct` (previously: `IProcessorSnapshot` - `interface`).
- `onStep` from `DebugRun` is called before `_processor.Step()` - thanks to this we get the current `ProcessorSnapshot`, not the state of the next instruction.
- Minor code edits.
- Compiler tests have been split into smaller files.

### Documentation
- **Hosting README:** fixed sections "API and constructors", "Callbacks and results", "Types and return values", "Files, loading, and documentation".
- **Root README:** code metrics moved to `docs/METRICS.md`.
- Minor documentation edits.

## [0.7.2] - 2026-10-30

### Added
- The compiler recognizes `const` (see the "Constness" section in the compiler README).
- New `ErrorCode`: `CodeGen_AssignmentToConst = 1316`, `CodeGen_IncrementOfConst = 1317`.
- `TokenTypeExtension.AsText` - no reflection (AOT-safe).
- `DiagnosticData` (`Nantuc.Kernel.Diagnostics`) - typed diagnostic argument.
- New fields in `VariableNode`, `ParameterNode`, `GlobalInfo`, `VarLocation` (`IsConst`/`IsPointedConst`).
- Tests for `const` (positive + negative - `RunCompile_ConstViolation`).

### Changed
- **BREAKING:** `ErrorReporter` - instance class (previously `static`).
- **BREAKING:** `IErrorMessageProvider.GetMessage` and `ErrorReporter.Throw` accept `ReadOnlySpan<DiagnosticData>` (previously `object`).
- `DefaultErrorMessageProvider` merges `overrides` on top of the standard templates (previously replacement).
- AST nodes have been split into separate files in `C/AST/`.
- `RegisterAllocationResult` has been moved to a separate file.
- More AOT-friendly: `Enum.ToString()` removed from diagnostics, `DiagnosticData` without boxing.

### Removed
- **BREAKING:** `ValidateAllCodesCovered` / `TryValidateAllCodesCovered`

### Documentation
- **Compiler README:** new sections "Constness (`const`)" and "Diagnostics: `DiagnosticData`"; updated tree, API table, pipeline, "What to fix", "What has been done".
- **Kernel.Diagnostics README:** new section about `DiagnosticData` and AOT; `ErrorReporter` described as instance; updated `ErrorCode`, `DefaultErrorMessageProvider`, examples.

## [0.7.1] - 2026-10-30

### Added
- `IdStateExtension` - extension class for converting `int` to `IdState`.
- New `HostStopped` member in `BiosStatus` - sent to the processor when `Stop()` is called on `Device` or `DeviceContext`.

### Changed
- **Sandbox:** the sandbox policy on the host is partially implemented; out of the box, the Nantuc VM runs only in a fully isolated sandbox - it can only send data and receive it on request via `IN`/`OUT`. The definition of "sandbox" in the root README has been corrected.
- `ResetMemoryRam` now passes the message `"Cannot clear RAM while device is running. Call Stop() first."` to `ThrowIfRunning()` instead of the default "Cannot launch program while device is running...".

### Fixed
- `InstructionDecode.HasNeed64IntData(Opcode opcode)` previously ignored `LOAD_UNSAFE` and `STORE_UNSAFE` - they are now included in the table.
- XML documentation for the `HostProject` class has been fixed and supplemented.

### Documentation
- More detailed XML documentation has been added to `AlignmentExtensions`.
- **Root README:** code metrics updated to current values.

## [0.7.0] - 2026-10-29

### Added
- The Nanasm compiler distinguishes `.data` and `.code` segments.
- `Nantuc.Hosting.Unsafe` - new classes for obtaining `Kernel` objects.
- Full support for WAsm and Native AOT.
- New tests:
  - check that the ID returned with invalid data is invalid;
  - check that `PortControllerBase` is safe on double `Dispose`;
  - check that when a device is removed from the system, its `Dispose` is called and the device is removed from the system.

### Changed
- Changelog started; the project version is fixed as 0.7.0.

### Fixed
- `HaltWakeTests` (`DebugRun_ShouldStopAfterStepLimit`, `ReleaseRun_ShouldStopAfterStepLimit`): fixed a bug where the property returned `StepCount` one greater than expected.

### Documentation
- Corresponding changes in the READMEs of affected sections.

> The changelog has been maintained since 2026-10-29; before that date, history is available only in commits.
