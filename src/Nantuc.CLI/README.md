# Nantuc.Cli - README

> Command-line interface for the Nantuc platform: compile projects to bytecode, run programs in the virtual machine, disassemble binaries, and manage include libraries.
> [← Root](../../README.md), [Common](../Nantuc.Common/README.md), [Contracts](../Nantuc.Contracts/README.md), [Diagnostics](../Nantuc.Diagnostics/README.md), [Kernel](../Nantuc.Kernel/README.md), [Compiler](../Nantuc.Compiler/README.md), [VmApplication](../Nantuc.VmApplication/README.md)

---

## Table of Contents

- [About this module](#about-this-module)
- [Installation](#installation)
- [Key components](#key-components)
- [Commands and options](#commands-and-options)
  - [compile](#compile)
  - [run](#run)
  - [disasm](#disasm)
  - [lib](#lib)
  - [help](#help)
  - [version](#version)
- [Usage examples](#usage-examples)
- [Dependencies](#dependencies)
- [Implementation notes](#implementation-notes)

---

## About this module

`Nantuc.Cli` is the command-line entry point for the Nantuc platform. The module is a thin wrapper over the public API of `Nantuc.VmApplication` and provides these commands:

- **compile** (`compile`, `nancl`, `build`) - compile project source files (Nantuc C / Nanasm) into a binary image `program.bin`;
- **run** - load and execute a compiled program in the virtual machine emulator;
- **disasm** - disassemble a binary image into a textual listing, or decompile it back into compilable Nanasm source with `-tn`;
- **lib** (`lib`, `include`) - manage include libraries (add, remove, check existence, list);
- **help** (`help`, `h`) - print usage help;
- **version** (`--version`, `version`) - print the package version.

The CLI contains no compilation or execution logic of its own - all operations are delegated to the corresponding services from `Nantuc.VmApplication` and `Nantuc.Compiler`. The module's job is to parse command-line arguments, configure the file service and project paths, invoke the required scenario, and print the result (or error) to the console.

The module targets `net10.0` and uses `Testably.Abstractions` for file system abstraction, which allows commands to be tested with `MockFileSystem`.

---

## Installation

The module is distributed as a **NuGet package** and is intended to be installed as a .NET global tool. The project has `<PackAsTool>true</PackAsTool>` enabled, so once the package is published it can be installed with:

```bash
dotnet tool install --global Nantuc.Cli
```

After installation, the `nantuc` command becomes available:

```bash
nantuc help
```

Update to the latest version:

```bash
dotnet tool update --global Nantuc.Cli
```

Uninstall:

```bash
dotnet tool uninstall --global Nantuc.Cli
```

> **Note:** installation requires the .NET SDK (or runtime) version 10.0 or newer, because the project targets `net10.0`.

---

## Key components

- **`CliApplication`** - the central command dispatcher. `Create(fileService, projectConfig, output, error)` builds an instance from an `ILibraryFileService`, an `IProjectFilesConfig`, and two `TextWriter` instances (output and error). `Run(ReadOnlySpan<string>)` parses the first argument as the command name, resolves aliases (`compile`/`nancl`/`build`, `lib`/`include`, `help`/`h`, `--version`/`version`), and passes the remaining arguments to the corresponding handler.
- **`ProjectsPathsConfig`** - an implementation of `IProjectFilesConfig`; its constructor takes `includePath`. It defines `BaseDirectory` (the current working directory), `ProjectPath` (same as `BaseDirectory`), `IncludePath` (the constructor argument; `Program` passes `AppContext.BaseDirectory/include`), `ExtensionsNanasm` (`".asm"`, `".nanasm"`) and `ExtensionsNantucC` (`".c"`, `".nc"`).
- **`FileSystemLibraryFileService`** - an implementation of `ILibraryFileService` on top of `IFileSystem`. It provides reading/writing of project files and includes, library management (add, remove, existence check, list), `TryGetFullPath` and the `FileSystem` property. Its constructor creates the include directory if it does not exist.
- **`CLIHelper`** - a set of static utilities for argument parsing: flag detection (`HaveFlag`), value extraction by flag (`TryGetArgByFlag`), and string-to-bytes conversion (`GetBytesFromText`).
- **Commands** (`CompileCommand`, `RunCommand`, `DisassembleCommand`, `LibCommand`, `ErrorCommand`) - encapsulate the logic of a specific scenario. `CompileCommand`, `RunCommand` and `DisassembleCommand` have a static `TryCreate` method that validates required arguments and creates an instance, or returns `false` and writes an error message. `DisassembleCommand` produces either the textual listing (`StringDisassembler`) or compilable Nanasm (`Disassembler` + `NanasmDecompiler`) depending on the `-tn`/`-toasm`/`-tonanasm` flag. `LibCommand` is created directly by `CliApplication`; `ErrorCommand` is not dispatched by `CliApplication`.
- **`Program.cs`** - assembles the application: creates a `RealFileSystem`, a `ProjectsPathsConfig` with the `include` path next to the executable, a `FileSystemLibraryFileService`, and calls `CliApplication.Create(...).Run(args)`.

---

## Commands and options

### compile

Compiles the project into a binary file `program.bin` and saves it to the specified directory.

**Required options:**
- `-s`, `-sv`, `-save <dir>` - the directory where `program.bin` will be written.

**Optional options:**
- `-o`, `-opt` - enable optimizations (AST + IR).

**Behavior:**
- Without the optimization flag, `Compile(BaseAddressProgram, false)` is called and the result is saved as-is.
- With the optimization flag, `CompileToIR(BaseAddressProgram, true)` is called, then `OptimizationIR(res, 5)` and `Build()`. `VmHostProjectBuilder` is built with `WithOptimizator(null)`, so `Build()` creates a default `VmCompilerOptimizator` (standard AST and IR rule sets).
- On compilation errors, prints `code.Errors` to the command's output writer (`wr`; `CliApplication` passes stdout there) and returns code `-1`.
- On success, saves `<dir>/program.bin` through `IFileService.SaveFile`; missing parent directories are created by `FileSystemLibraryFileService.SaveFile`.

**Example:**
```bash
nantuc compile -s bin -o
```

---

### run

Loads a binary file into the virtual machine emulator and executes it.

**Required options:**
- `-p`, `-prog <file>` - path to `program.bin` (or another image).

**Optional options:**
- `-ram`, `-ram-size`, `-r <size>` - RAM size (default `1MB`). Valid values: `64B` ... `2GB`.
- `-ps`, `-port-size`, `-port <size>` - port size (default `1KB`). Valid values: `64B` ... `512KB` (powers of two).
- `-dps`, `-device-per-port`, `-device-on-port <size>` - ports per device (default `16B`). The parser accepts `8B`, `16B`, `32B`, `64B`, `128B`, `256B`, `512B`, `1KB`; the help text lists only `8B` ... `256B`.
- `-l`, `-limit <N>` - maximum number of execution steps (default: unlimited). A non-positive or unparseable value is ignored and leaves the limit unlimited.
- `-t`, `-timer`, `-lt` - enable the timer (`LaunchOptions.ShowTimer`). The CLI always prints `Total steps: <N>, Elapsed: <mm:ss.fff>` after the run; without `-t` the elapsed time is zero.
- `-dm`, `-dumpm`, `-dump-memory <file>` - after execution, write a full RAM dump (`ctx.GetAllRamAsNewArray()`) as raw bytes to exactly `<file>`. Parent directories are created if needed. The value must be a file path: an empty path, a path ending with a directory separator, or an existing directory is rejected with exit code `-2`.
- `-dr`, `-dumpr`, `-dump-registers <file>` - after execution, write a register dump to exactly `<file>`: 32 lines of the form `r0: <value>` (one line per register). Parent directories are created if needed. The same file-path validation as for `-dm` applies.

**Behavior:**
- Reads the image through `IFileService.ReadFile`, converts it to bytes with Latin1, creates a `VmEmulatorBuilder` and configures the port size and ports per device.
- Registers the VM device (`DeviceSpec.Create(ram)`) at sector `0` and the I/O device `SynchronousIOStream(Console.Out, PortCharEncoding.Utf16)` as `"iostream"` at sector `1`.
- Loads the program at address `0` with `TryLoadProgram`. On load failure, prints the error and returns `-1`.
- Runs the program with `ctx.Run(new LaunchOptions(0, limit, showTimer))`, which returns `ProcessorResult(Fault, Elapsed, Steps)`. It always prints `Total steps` and `Elapsed`; if `res.Fault.Status != BiosStatus.EndProgram`, it prints the fault status, fault data, instruction pointer and opcode.
- Writes the requested memory/register dumps, then returns `(int)regs[RegType.r0]` as the process exit code.

**Example:**
```bash
nantuc run -p bin/program.bin -ram 4MB -l 100000 -t
```

---

### disasm

Disassembles a binary image. By default it prints a textual listing; with `-tn`/`-toasm`/`-tonanasm` it works as a decompiler and emits compilable Nanasm source.

**Required options:**
- `-f`, `-file <file>` - path to the binary file.

**Optional options:**
- `-cs`, `-codes <N>` - size of the code section in bytes (default: file size). The remaining bytes after `-cs` are treated as the `.data` section.
- `-tn`, `-toasm`, `-tonanasm` (aliases `-to-asm`, `-to-nanasm`) - emit compilable Nanasm instead of the textual listing.
- `-s`, `-save <dir>` - save the result to `<dir>/result-decompile.txt` (listing) or `<dir>/result-decompile.nanasm` (`-tn`) instead of printing to the console.

**Behavior:**
- Reads the file and converts text to bytes (Latin1).
- Listing mode calls `StringDisassembler.Disassemble(bytes, codeSize)`.
- Decompiler mode calls `Disassembler.Disassemble(bytes, codeSize)` to build a `DisassemblyResult` and then `result.ToNanasm()` (`NanasmDecompiler.Decompile`). Control-flow targets and absolute memory/data addresses become synthetic labels `label_1`, `label_2`, ... in ascending address order; the `.data` section is emitted as `.byte` directives, 8 bytes per directive (the last one may be shorter), without splitting data by type.
- For byte-identical reassembly of an image with `.data`, pass the code section size including 8-byte alignment padding as `-cs` (for `CompilationResult` this is `CodeSize`). The decompiler rejects a data section that does not start on an 8-byte boundary, incomplete instructions, and undecoded trailing bytes: it writes the reason to stderr and returns `-1`.
- The decompiled source can be compiled by placing it as a `.nanasm` file in a project and running `nantuc compile`; build it without other sources so that absolute addresses and layout stay unchanged.
- `-cs` must be a non-negative integer; an invalid value writes an error and returns `-2`.
- If `savePath` is not set, prints the text to the console; otherwise saves the result file and reports `result saved in: <target>`.

**Example:**
```bash
nantuc disasm -f bin/program.bin -cs 64 -s out
nantuc disasm -f bin/program.bin -cs 64 -tn -s out
```

---

### lib

Manages include libraries.

**Actions:**

| Action   | Arguments | Description |
|----------|-----------|-------------|
| `add`    | `<name> <content>` or `-p <file>` / `-path <file>` | Add an include from a string or from a file. With `-p`/`-path`, the include name is the file name of the given path. |
| `remove` | `<name>` | Remove an include by name. |
| `exist`  | `<name>` | Check whether an include exists. Returns exit code `0` (yes) or `1` (no); prints `Да`/`Нет`. |
| `list`   | - | List all includes. |

**Examples:**
```bash
nantuc lib add -p ./extra.inc
nantuc lib add mylib "int foo() { return 42; }"
nantuc lib list
nantuc lib exist mylib
nantuc lib remove mylib
```

---

### help

Prints `CliMessages.UsageText` to stdout and returns `0`. Available as `help` or `h`.

```bash
nantuc help
```

---

### version

Prints the package version in the form `nantuc <PackageVersion>` and returns `0`. Available as `--version` or `version`.

```bash
nantuc --version
```

---

## Usage examples

1. **Compile a project with optimizations:**
   ```bash
   nantuc compile -s ./bin -o
   ```

2. **Run a program with a step limit and timer:**
   ```bash
   nantuc run -p ./bin/program.bin -ram 8MB -ps 4KB -l 500000 -t
   ```

3. **Disassemble the first 128 bytes and save the result:**
   ```bash
   nantuc disasm -f ./bin/program.bin -cs 128 -s ./out
   ```

4. **Decompile the code section and the `.data` section into compilable Nanasm:**
   ```bash
   nantuc disasm -f ./bin/program.bin -cs 128 -tn -s ./out
   ```

5. **Add an include from a file and check its existence:**
   ```bash
   nantuc lib add -p ./print.nc
   nantuc lib exist print.nc
   ```

---

## Dependencies

`Nantuc.Cli` references:

- **`Nantuc.VmApplication.Extensions`** - provides `VmHostProjectBuilder`, `VmEmulatorBuilder`, `CompilationResult`, `DeviceSpec`, `SynchronousIOStream`, `Disassembler`, `DisassemblyResult`, `NanasmDecompiler`, `StringDisassembler`, and other types required for compilation, execution, disassembly, and decompilation.
- **`Nantuc.Compiler`** (transitively via `VmApplication.Extensions`) - the Nantuc C compiler and assembler.
- **`Nantuc.Kernel`** (transitively) - the virtual machine kernel.
- **`Nantuc.Common`** - shared types (`RamSize`, `PortSize`, `DevicePortSize`, `BiosStatus`, `RegType`, etc.).
- **`Testably.Abstractions`** `11.1.0` - file system abstraction for testability.

---

## Implementation notes

- **Default include path** - `Program` passes `Path.Combine(AppContext.BaseDirectory, "include")` to `ProjectsPathsConfig`. `Program` and the `FileSystemLibraryFileService` constructor create the directory if it does not exist.
- **Project and includes** - when reading a file, `FileSystemLibraryFileService` first looks in `IncludePath`, then in `ProjectPath` (the current working directory). `SaveFile` overwrites a file already present in `IncludePath`; otherwise it writes to `ProjectPath`.
- **Encoding** - project and include files are read and written in UTF-8. Binary images are converted to/from strings using Latin1 encoding (byte-for-byte correspondence).
- **Return codes** - commands return `0` on success and negative values on errors: `-1` on compilation/execution failure, a decompiler error, `lib` errors, or no command; `-2` on invalid arguments; `-3` on an unknown command; `-4` when `compile`, `run` or `disasm` is invoked with no arguments at all. `lib exist` returns `1` if the include is not found (a check result, not an error). `run` returns `(int)regs[RegType.r0]`, so a successful program can return any integer value.
- **Optimization** - with `compile -o`, `VmHostProjectBuilder` is given a null optimizator, so `Build()` creates a default `VmCompilerOptimizator` with the standard AST and IR rule sets; `CompileToIR(..., true)` is followed by 5 passes of `OptimizationIR(res, 5)` and `Build()`.
