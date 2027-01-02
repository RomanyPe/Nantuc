# Nantuc Virtual Machine Bytecode Specification

> Format version: 1
> Target platform: `Nantuc.Common` / `Nantuc.Compiler`
> Status: implemented in the reference interpreter (`Processor.Step`, `InstructionDecoder`) and in the Nantuc C/nanasm code generator.

---

## 1. Terminology and conventions

- **Bytecode** - a sequence of 32-bit instruction words and 64-bit immediate operands, placed in RAM.
- **Instruction word** - a 32-bit `uint`, read from memory as **little-endian** (`MemoryBus.TryReadInt32LE*`).
- **Immediate** - a 64-bit value, read from memory as **little-endian** via the checked `TryReadInt64LE` at `AlignUp(rIP_after_instr, 8)`; an out-of-bounds immediate is a `SegmentationFault`.
- **VM** - the virtual processor implemented in `Processor`.
- **Loader** - `Device.LoadProgram` (copies the program bytes into RAM and initializes `rHP`).

Key requirement: **the base address at which the program is loaded must be a multiple of 8** for correct immediate reading.

---

## 2. Machine model

### 2.1. Registers

32 registers of 64 bits each (`[InlineArray(32)]` in `Processor`). Indexing is by `RegType` (0..31).

| Index | Name   | Purpose |
|------:|--------|---------|
| 0–27  | `r0..r27` | General-purpose registers |
| 28    | `rFL` | Flags: bit 0 = Zero, bit 1 = Negative, bit 2 = Carry |
| 29    | `rSP` | Stack Pointer - stack pointer (grows downward) |
| 30    | `rHP` | Heap Pointer - heap pointer |
| 31    | `rIP` | Instruction Pointer - address of the next instruction |

**`rFL` flags are updated only by `CMP` and `TEST`.** Arithmetic and logical instructions do not change the flags.

### 2.2. Processor state

- `IsRunning` - whether the program is executing.
- `IsSleeping` - the processor is in `HALT` mode (waiting to be woken).

### 2.3. Initial initialization (`LaunchProgram`)

| Field  | Value |
|--------|-------|
| `rIP` | the `startAddress` argument (address of the first instruction) |
| `rSP` | `AlignDown(RAM.Length, 8)` - top of RAM |
| `rFL` | `0` |
| `IsRunning` | `true`, `IsSleeping = false` |
| `rHP` | set by `Device.LoadProgram` / `InitRegHP` to `AlignUp(loadAddress + programLength, 8)` |

### 2.4. Address format

- RAM is addressed by bytes, length is `RAM.Length` (a power of two, ≥ 64 bytes).
- Ports - a separate byte space, divided into sectors of `PortsOnDevice` ports each.

---

## 3. Instruction format

### 3.1. 32-bit word (little-endian)

```
bits:  31 ... 20  |  19 ... 18   |  17 ... 13   |  12 ... 8   |  7 ... 0
       spare    | DataSize   |   Reg2     |   Reg1    | OpCode
       (12 bits)| (2 bits)   |  (5 bits)  |  (5 bits) | (8 bits)
```

- **OpCode** (8 bits) - operation code (`OpCode`).
- **Reg1** (5 bits) - first register operand, usually the destination.
- **Reg2** (5 bits) - second register operand, usually the source.
- **DataSize** (2 bits) - data size (`OpCodeSize`): for the LOAD/STORE group **and for CASTZ/CASTS**.
- **Bits 20–31** - reserved, must be zero.

Decoder (reference): `InstructionDecoder.GetOpCode/GetReg1/GetReg2/GetDataSizeCode`.

### 3.2. Total instruction length

| Form | Length | When |
|------|--------|------|
| Register–register / no operands / one register + size | **4 bytes** | all except those listed below |
| Instruction + immediate | **12 bytes** (4 + 4 padding + 8) | if `InstructionDecoder.HasNeed64IntData(opCode) == true` |

**The immediate** is read at address `AlignUp(rIP_after_instr, 8)`. The padding between the instruction and the immediate is ignored (may be anything, usually 0). After reading, `rIP = immediate_addr + 8`.

**Instruction fetch:** `Processor.Step` reads the word through the checked `MemoryBus.TryReadInt32LE`, so `rIP` must be 4-byte aligned and `rIP + 4 <= RAM.Length`. Otherwise the step returns `AlignmentFault` / `SegmentationFault` (with `FaultData` = the address) before decoding anything. Branch targets are validated only against `RAM.Length`; 4-byte alignment of a target is the program's responsibility.

**CASTZ/CASTS are 4-byte instructions** without an immediate (they use DataSize as a parameter).

### 3.3. Register operands by opcode

| Operand | What it encodes |
|---------|-----------------|
| `Reg1`  | destination (dst) / left operand / sole operand (including for CASTZ/CASTS) |
| `Reg2`  | source (src) / right operand / port (for IN/OUT); **unused** for CASTZ/CASTS |

See the opcode table (§ 4) for the specific conventions.

### 3.4. DataSize (`OpCodeSize`)

| Code (`b2b1`) | Value | Size | Address alignment requirement |
|:-------------:|-------|-----:|-------------------------------|
| `00` | `S8`  | 1 byte  | - |
| `01` | `S16` | 2 bytes | 2 (`addr & 1 == 0`) |
| `10` | `S32` | 4 bytes | 4 (`addr & 3 == 0`) |
| `11` | `S64` | 8 bytes | 8 (`addr & 7 == 0`) |

Used by `LOAD`, `STORE`, `LOAD_IND`, `STORE_IND`, their `_UNSAFE` variants, **as well as `CASTZ` and `CASTS`** (in the latter it denotes the truncation/extension width).

---

## 4. Opcodes (registry)

All values are from 0 to **48**; the original declaration is `OpCode : byte`. The values are fixed by declaration order and cannot be reordered without updating the decoder and saved images.

| # | Mnemonic | Reg1 | Reg2 | Size | Immediate | Brief meaning |
|--:|----------|------|------|:----:|:---------:|---------------|
| 0  | `NOP`            | - | - | - | - | no operation |
| 1  | `END`            | - | - | - | - | normal program termination |
| 2  | `MOV`            | dst | src | - | - | `dst = src` |
| 3  | `LOAD`           | dst | - | + | + | `dst = [addr]` (checked) |
| 4  | `STORE`          | src | - | + | + | `[addr] = src` (checked) |
| 5  | `LDI`            | dst | - | - | + | `dst = imm` |
| 6  | `LOAD_IND`       | dst | addr | + | - | `dst = [Reg2]` (checked) |
| 7  | `STORE_IND`      | src | addr | + | - | `[Reg2] = Reg1` (checked) |
| 8  | `ADD`            | dst | src | - | - | `dst += src` |
| 9  | `SUB`            | dst | src | - | - | `dst -= src` |
| 10 | `MULT_INT`       | dst | src | - | - | `dst *= src` (wrap-around, unsigned) |
| 11 | `SHR`            | dst | shift | - | - | `dst >>= (byte)shift` |
| 12 | `SHL`            | dst | shift | - | - | `dst <<= (byte)shift` |
| 13 | `INC`            | reg | - | - | - | `reg += 1` |
| 14 | `DEC`            | reg | - | - | - | `reg -= 1` |
| 15 | `DIV`            | dst | src | - | - | `dst /= src` (unsigned), `DivOnZero` if 0 |
| 16 | `AND`            | dst | src | - | - | `dst &= src` |
| 17 | `OR`             | dst | src | - | - | `dst \|= src` |
| 18 | `XOR`            | dst | src | - | - | `dst ^= src` |
| 19 | `NOT`            | reg | - | - | - | `reg = ~reg` |
| 20 | `JMP`            | - | - | - | + | `rIP = target` |
| 21 | `JZ`             | - | - | - | + | if Z: `rIP = target` |
| 22 | `JNZ`            | - | - | - | + | if !Z: `rIP = target` |
| 23 | `JG`             | - | - | - | + | if !N && !Z: `rIP = target` |
| 24 | `JL`             | - | - | - | + | if N: `rIP = target` |
| 25 | `PUSH`           | src | - | - | - | push 8 bytes |
| 26 | `POP`            | dst | - | - | - | pop 8 bytes |
| 27 | `CALL`           | - | - | - | + | push rIP; `rIP = target` |
| 28 | `RET`            | - | - | - | - | `rIP = pop` |
| 29 | `IN`             | dst | port | - | - | `dst = port[port]` |
| 30 | `OUT`            | src | port | - | - | `port[port] = (byte)src` |
| 31 | `CALL_IND`       | addr | - | - | - | `CALL [Reg1]` (checked) |
| 32 | `JMP_IND`        | addr | - | - | - | `JMP [Reg1]` (checked) |
| 33 | `HALT`           | - | - | - | - | `IsSleeping = true` |
| 34 | `WAKE`           | - | - | - | - | no-op in the stream; as an external command - wake-up |
| 35 | `WAKE_INT`       | port | - | - | - | wake the device at `port[Reg1]` |
| 36 | `LOAD_UNSAFE`    | dst | - | + | + | `dst = [addr]` (unchecked) |
| 37 | `STORE_UNSAFE`   | src | - | + | + | `[addr] = src` (unchecked) |
| 38 | `STORE_IND_UNSAFE` | src | addr | + | - | `[Reg2] = Reg1` (unchecked) |
| 39 | `LOAD_IND_UNSAFE`  | dst | addr | + | - | `dst = [Reg2]` (unchecked) |
| 40 | `CMP`            | left | right | - | - | updates `rFL` based on `left - right` |
| 41 | `TEST`           | left | right | - | - | updates `rFL` based on `left & right` |
| 42 | `MOD`            | dst | src | - | - | `dst %= src` (unsigned), `DivOnZero` if 0 |
| 43 | `CASTZ`          | reg | - | + | - | `reg = zero-extend(reg, size)` - mask of the low `size` bytes |
| 44 | `CASTS`          | reg | - | + | - | `reg = sign-extend(reg, size)` - sign extension |
| 45 | `JA`             | - | - | - | + | if !C && !Z: `rIP = target` |
| 46 | `JB`             | - | - | - | + | if C: `rIP = target` |
| 47 | `ABORT`          | - | - | - | + | returns `(BiosStatus)imm` as the instruction status |
| 48 | `PROBE`          | port | dst | - | - | `dst = 1` if a device is present at `port`, otherwise `0` (no I/O side effects) |

> **Important:** the opcodes `NOP = 0` and `END = 1` are semantically incompatible with the usual "no operation" in the context of `ProcessorFault`; see § 12 item 3.

An immediate operand is present **only** for opcodes marked `HasNeed64IntData = true`. In the reference implementation:

```
LDI, LOAD, STORE, LOAD_UNSAFE, STORE_UNSAFE,
CALL, JMP, JZ, JNZ, JG, JL, JB, JA, ABORT
```

> **Correction:** in a previous version of the specification, `LOAD_IND`/`STORE_IND` and their `_UNSAFE` variants were erroneously included in this list. Those opcodes take the address from `Reg2` and do **not** read an immediate. The implementation (`InstructionDecoder.HasNeed64IntData`) contains exactly the **14** opcodes listed above; `JA`/`JB` were added together with the opcodes themselves, and `ABORT` was added with its status immediate.

> **`HasNeed64IntData` bounds check:** implemented against `OpCodeExtension.LastValue` (`PROBE`): for `(uint)opCode > LastValue` it throws `ArgumentOutOfRangeException`. Consumers that work with arbitrary 32-bit words (disassembler, `Processor.CurrentProcessorSnapshot`, `BytecodeExtension`) must check `OpCodeExtension.IsDefined()` (or the range) before calling it.

---

## 5. Instruction semantics

### 5.1. System

| Opcode | Action |
|--------|--------|
| `NOP` | empty operation, `rIP` has already been advanced by 4 |
| `END` | `IsRunning = false`; returns `BiosStatus.EndProgram`; then - `IProcessorPolicy.ShouldContinue`, whose answer overwrites `IsRunning` |
| `ABORT` | reads the 64-bit immediate `imm`, returns `(BiosStatus)imm` as the instruction status (e.g. `SegmentationFault`) |

### 5.2. Moves and load-store

**`MOV Reg1, Reg2`** -> `Reg1 = Reg2` (full 64 bits).

**`LDI Reg1, imm`** -> `Reg1 = imm` (64-bit immediate from the stream).

**`LOAD[.size] Reg1, [imm]`** - checked read:
1. `addr = imm`
2. alignment check by `size` (`addr & (N-1) == 0`)
3. check `addr + N <= RAM.Length`
4. read `N` bytes little-endian, extend to 64 bits **unsigned** (zero extension)
5. `Reg1 = value`

Errors: `AlignmentFault` (with `FaultData = addr`), `SegmentationFault` (with `FaultData = addr`).

**`STORE[.size] [imm], Reg1`** - checked write:
1. `addr = imm`
2. the same checks
3. write the low `N` bytes of `Reg1` little-endian into `[addr]`

**`LOAD_IND[.size] Reg1, Reg2`** - same as `LOAD`, but `addr = Reg2`.

**`STORE_IND[.size] Reg1, Reg2`** - same as `STORE`, but `addr = Reg2`.

**`*_UNSAFE` variants** - no checks. Behavior when out of bounds or when alignment is violated - **undefined** (`Unsafe.ReadUnaligned`/`WriteUnaligned` through a pointer outside the buffer).

### 5.2.1. Size casting

**`CASTZ[.size] Reg1`** - zero-extend (mask):
1. `mask = MaskOf(size)` - the low `size` bytes (for `S8` - `0xFF`, `S16` - `0xFFFF`, `S32` - `0xFFFFFFFF`, `S64` - `0xFFFFFFFFFFFFFFFF`)
2. `Reg1 = Reg1 & mask`

Result: a value in the range `[0, 2^(8·size) − 1]`.

**`CASTS[.size] Reg1`** - sign-extend:
1. `Reg1 = (signed)(Reg1 & mask)` - the upper bits of the register are filled with the sign bit of the `size`-bit value
2. For `S64` - identity operation
3. Result: a value in the range `[−2^(8·size−1), 2^(8·size−1) − 1]` for signed interpretation

Both instructions:
- **4 bytes**, no immediate
- Use only `Reg1` and `DataSize`
- Do not change `rFL` or other registers
- Are used by the Nantuc C code generator to implement **narrow type overflow** (see Appendix A)

### 5.3. Arithmetic (unsigned, 64-bit, wrap-around)

All instructions modify only `Reg1`.

| Opcode | Formula |
|--------|---------|
| `ADD Reg1, Reg2` | `Reg1 = Reg1 + Reg2` |
| `SUB Reg1, Reg2` | `Reg1 = Reg1 - Reg2` |
| `MULT_INT Reg1, Reg2` | `Reg1 = Reg1 * Reg2` (overflow discarded) |
| `DIV Reg1, Reg2` | `Reg1 = Reg1 / Reg2` (unsigned); `DivOnZero` if `Reg2 == 0` |
| `MOD Reg1, Reg2` | `Reg1 = Reg1 % Reg2` (unsigned); `DivOnZero` if `Reg2 == 0` |
| `INC Reg1` | `Reg1 += 1` |
| `DEC Reg1` | `Reg1 -= 1` |
| `SHR Reg1, Reg2` | `Reg1 >>= (byte)Reg2` (low byte) |
| `SHL Reg1, Reg2` | `Reg1 <<= (byte)Reg2` (low byte) |

### 5.4. Logical

| Opcode | Formula |
|--------|---------|
| `AND Reg1, Reg2` | `Reg1 &= Reg2` |
| `OR Reg1, Reg2`  | `Reg1 \|= Reg2` |
| `XOR Reg1, Reg2` | `Reg1 ^= Reg2` (typically for zeroing: `XOR Rn, Rn`) |
| `NOT Reg1`       | `Reg1 = ~Reg1` |

### 5.5. Comparisons (update `rFL`)

`rFL` (28): bit 0 - **Zero (Z)**, bit 1 - **Negative (N)**, bit 2 - **Carry (C)**, bit 3 - **Overflow (OF)**. The other bits are 0.

**`CMP Reg1, Reg2`** - computes `res = Reg1 - Reg2` (64-bit, unsigned):
- `Z = (res == 0)`
- `N = (res >> 63) & 1`
- `C = (v1 < v2) ? 1UL : 0UL` (borrow)
- `OF = ((v1 ^ v2) & (v1 ^ res)) >> 63` (signed overflow of the difference)

`Reg1`/`Reg2` are not modified.

**`TEST Reg1, Reg2`** - computes `res = Reg1 & Reg2`:
- `Z = (res == 0)`
- `N = (res >> 63) & 1`
- `C = 0`, `OF = 0`

`Reg1`/`Reg2` are not modified.

### 5.6. Control flow

> check `target < RAM.Length`; on failure - `SegmentationFault`; otherwise `rIP = target`

**`JMP target`** -> `rIP = target`.

**`JZ target`** - if `Z=1`, `rIP = target`.

**`JNZ target`** - if `Z=0`, `rIP = target`.

**`JG target`** - if `Z=0` and `N == OF`, `rIP = target` (signed "greater").

**`JL target`** - if `N != OF`, `rIP = target` (signed "less").

**`JA target`** - if `C=0` and `Z=0`, `rIP = target` (unsigned "above").

**`JB target`** - if `C=1`, `rIP = target` (unsigned "below").

**`JMP_IND Reg1`** - `target = Reg1`.

**`CALL target`** - subroutine call:
1. `if rSP < 8 -> SegmentationFault`
2. `sp = rSP - 8`
3. `if rHP >= sp -> SegmentationFault` (stack/heap collision)
4. `RAM[sp] = rIP` (checked 8-byte LE write; on failure its status is returned and `rSP`/`rIP` stay unchanged)
5. `rSP = sp; rIP = target`

**`CALL_IND Reg1`** - `target = Reg1`; check `target < RAM.Length`; on failure - `SegmentationFault`; otherwise - equivalent to `CALL target`.

**`RET`** - return:
1. `if rSP >= stackBase -> StackUnderflow`
2. `rIP = RAM[rSP]` (checked 8-byte LE read; on failure its status is returned)
3. `if rIP >= RAM.Length -> SegmentationFault`
4. `rSP += 8` (only after a successful read and target check)

`stackBase` - the value of `rSP` immediately after `LaunchProgram` (top of RAM, aligned down to 8).

### 5.7. Stack

**`PUSH Reg1`**:
1. `if rSP < 8 -> SegmentationFault`
2. `sp = rSP - 8`
3. `if rHP >= sp -> SegmentationFault`
4. `RAM[sp] = Reg1` (checked write of 8 bytes)
5. if the write fails -> return its status
6. `rSP = sp`

**`POP Reg1`**:
1. `value = RAM[rSP]` (checked read of 8 bytes LE)
2. if the read fails -> return the status
3. `Reg1 = value; rSP += 8`

### 5.8. I/O ports

Port space: `PortBus.TotalPorts = 2^ports.Log2`, sector size `2^portsOnDev.Log2`. Address = `(sector << shift) | offset`, where `shift = portsOnDev.Log2`.

**`IN Reg1, Reg2`** - `addr = Reg2`; `Reg1 = PortBus.ReadPort(addr)`. If no device is registered at the address -> `NullDeviceInput`, `FaultData = addr`. The device returns **1 byte**, zero-extended to 64 bits.

**`OUT Reg1, Reg2`** - `addr = Reg2`; `PortBus.WritePort(addr, (byte)Reg1)`. If the device is absent -> `NullDeviceOutput`. Only the low byte of `Reg1` is transmitted.

**`WAKE_INT Reg1`** - `addr = Reg1`; `PortBus.WakeProcessor(addr)`. If the device is not found -> `NullDeviceOutput`. The device receives a `WakeProcessor()` signal that clears `IsSleeping` on the next step.

**`PROBE Reg1, Reg2`** - `addr = Reg1`; `Reg2 = PortBus.HasDevice(addr) ? 1 : 0`. The instruction only checks whether a device is registered for the port sector. It does not call `ReadPort`, `WritePort`, or `WakeProcessor`, does not modify any other register or flags, and always returns `Success` (a missing device is not an error).

### 5.9. Sleep

**`HALT`** - `IsSleeping = true`. Processing of external commands continues, but program body steps are not executed.

**`WAKE`** - as an instruction in the program body: no-op (`Success`). As an **external command** via `EnqueueExternalCommand` or `PortBus.WakeProcessor` - clears `IsSleeping`.

**`WAKE_INT Reg1`** - see 5.8. I/O ports

---

## 6. Memory model

### 6.1. RAM

- A single byte address space `[0, RAM.Length)`.
- Byte order: **little-endian** (endianness is fixed by `NativeMemoryBuffer` on all platforms).
- Size: `RamSize` (a power of two, 64 B ... 2 GiB). By default allocated via `NativeMemory.AllocZeroed`.

### 6.2. Checked vs unchecked accesses

| Aspect | Checked (`LOAD`/`STORE`/`LOAD_IND`/`STORE_IND`) | Unchecked (`*_UNSAFE`) |
|--------|----------------------------------------------------|----------------------------|
| Alignment check | yes (for `S16/S32/S64`) | no |
| Bounds check | yes (`addr + N <= Length`) | no |
| Error status | `AlignmentFault` / `SegmentationFault` | n/a, UB |
| `FaultData` | address | n/a |
| Return value on read error | 0 | UB |

### 6.3. Immediate operands

- Read via the checked `MemoryBus.TryReadInt64LE` **after** `AlignUp(rIP_after_instr, 8)`; if the address is out of bounds - `SegmentationFault` with `FaultData` = address, `rIP` is not advanced.
- Address = `AlignUp(rIP_after_instr, 8)`.
- After a successful read, `rIP = addr + 8`.

---

## 7. I/O ports

- Address space: `PortBus.TotalPorts` (a power of two, `PortSize`).
- Divided into `SectorCount = TotalPorts / PortsOnDevice` sectors.
- One sector = one device (`IPortController`).
- Address: `sector = addr >> shift`, `offset = addr & (PortsOnDevice - 1)`, `shift = log2(PortsOnDevice)`.
- Sectors 0..`SectorCount-1`. If the sector is not registered - error (`NullDeviceInput`/`NullDeviceOutput`).

A device implements `ReadPort(offset) -> byte` and `WritePort(offset, value)`.

---

## 8. Fault model

### 8.1. Statuses (`BiosStatus : byte`)

| Code | Name | Meaning |
|----:|-----|-------|
| 0  | `Success` | success (default, safe value) |
| 1  | `SegmentationFault` | out of RAM bounds / stack-heap collision |
| 2  | `AlignmentFault` | incorrect address alignment |
| 3  | `EndProgram` | normal termination (`END`) |
| 4  | `HostStopped` | host-side stop (`Stop`) |
| 5  | `NotImplementedOpCode` | opcode has no handler |
| 6  | `NullDeviceInput` | no input device |
| 7  | `NullDeviceOutput` | no output device / wake port |
| 8  | `InfinityLoop` | step limit / policy triggered |
| 9  | `DivOnZero` | division by zero (`DIV`, `MOD`) |
| 10 | `NotSupportedOpCode` | opcode is known but not supported |
| 11 | `StackUnderflow` | `RET` on an empty stack / stack overflow |
| 12 | `UnsafeOpCodeForbidden`| use of an unsafe `OpCode` when forbidden in advance by the `IProcessorPolicy.AllowUnsafeOpCodes` policy |

`ABORT` allows a program to return any of these statuses explicitly: `ABORT SegmentationFault`, `ABORT DivOnZero`, etc. `Processor.IsTerminal` returns `true` for `EndProgram`, `NotImplementedOpCode`, `NotSupportedOpCode`, `UnsafeOpCodeForbidden`, `HostStopped`, and `InfinityLoop` (within the defined range up to `BiosStatusExtension.LastValue`), so those statuses stop execution regardless of `IProcessorPolicy.ShouldContinue`. Other non-`Success` statuses (for example, `SegmentationFault` or `DivOnZero`) still go through `IProcessorPolicy.ShouldContinue`; the default policy stops execution for them.

### 8.2. `ProcessorFault`

When a status ≠ `Success` is obtained (including the "normal" `EndProgram`, `HostStopped`, `InfinityLoop`), a snapshot is formed:

```csharp
ProcessorFault(BiosStatus Status,
               ulong FaultData,
               ulong InstructionPointer,
               OpCode OpCode);
```

- `InstructionPointer` - for an instruction-handler fault: `rIP` immediately after reading the 4-byte word (i.e. the next instruction, or the address after the immediate); for a fetch fault: the address that failed to fetch (`ipBefore`, not advanced).
- `OpCode` - the actual opcode; the value `OpCode.NOP` (0) is reserved for "unknown/no opcode" (a debatable decision, but fixed).
- `FaultData` - context: memory address, port number, opcode, etc.

Then `IProcessorPolicy.ShouldContinue(fault)` is called; its answer is written to `IsRunning`. The policy **must** distinguish "real errors" from the "normal" `EndProgram`/`HostStopped`/`InfinityLoop`.

---

## 9. Step execution (`Processor.Step`)

Pseudocode of one step:

```
1. If _hasCommand:
     a. _hasCommand = false.
     b. Process all external commands (_externalCommands); if the queue is still
        non-empty afterwards - set _hasExternalCommand/_hasCommand back to true.
     c. Process all external statuses (_statusFromSimulation):
        - on a non-zero status - form a ProcessorFault and query the policy;
        - if the queue is still non-empty afterwards - set the flags back.
2. If !IsRunning || IsSleeping -> exit.
3. rIP_cur = rIP                                   // ipBefore for faults
4. rawInst = RAM[rIP_cur]                          // checked TryReadInt32LE: 4-byte
                                                   // alignment + bounds
5. If the fetch failed -> fault(status, ipBefore), policy, exit the step.
6. opCode = Decode(rawInst).OpCode
7. rIP = rIP_cur + 4
8. status = switch(opCode) { ... Instruction*(...) ... }
9. If status != Success:
     _faultData = new(status, _lastFaultData, ipBefore, opCode)
     _lastFaultData = 0
     IsRunning = policy.ShouldContinue(_faultData)   // IsTerminal overrides to false
```

Important: `_lastFaultData` is set inside the handler before returning the status (e.g. `FaultData` from `MemoryBus`, the port number, the `NotImplementedOpCode` opcode) and is cleared to `0` after the fault snapshot is formed.

---

## 10. DirectAssembler syntax

Implemented in `AssemblerParser` (nanasm-compatible text). **Case-insensitive** for mnemonics and registers.

### 10.1. Registers

`r0..r27`, `rFL`, `rSP`, `rHP`, `rIP`.

### 10.2. Mnemonics

- No operands: `NOP`, `END`, `RET`, `HALT`, `WAKE`.
- One register: `INC`, `DEC`, `NOT`, `PUSH`, `POP`, `JMP_IND`, `CALL_IND`, `WAKE_INT`.
- **One register + size: `CASTZ[.size] reg`, `CASTS[.size] reg`**.
- Two registers: `MOV`, `ADD`, `SUB`, `AND`, `OR`, `XOR`, `IN`, `OUT`, `SHR`, `SHL`, `DIV`, `MULT_INT`, `MOD`, `CMP`, `TEST`, `PROBE`.
- `LDI reg, imm`: `imm` - a number (`0x...` or decimal) or a label.
- `ABORT status`: `status` - a `BiosStatus` name (case-insensitive, e.g. `SegmentationFault`) or a numeric code; it is encoded as a 64-bit immediate. `BiosStatus` names are also accepted anywhere a numeric operand is expected (e.g. `LDI r0, DivOnZero`).
- `PROBE portReg, destReg`: checks whether a device is present for the port address in `portReg` and writes `1` or `0` to `destReg`; no immediate and no special parsing rules.
- `LOAD[.size] reg, addr`, `STORE[.size] addr, reg`: `addr` - a number or a label.
- `LOAD_IND[.size] reg, reg`, `STORE_IND[.size] reg, reg` - similarly.
- `LOAD_UNSAFE[.size]`, `STORE_UNSAFE[.size]`, `LOAD_IND_UNSAFE[.size]`, `STORE_IND_UNSAFE[.size]` - similarly, without checks.
- Jumps: `JMP`, `JZ`, `JNZ`, `JG`, `JL`, `JA`, `JB`, `CALL` - a label or an absolute address.

**Example (CASTZ/CASTS):**
```asm
CASTZ.S8 r0     ; mask 8 bits: r0 &= 0xFF
CASTS.S32 r1    ; sign extension 32->64: r1 = (int)(r1 & 0xFFFFFFFF)
CASTZ r2        ; equivalent to CASTZ.S64 - no-op (size defaults to S64)
```

### 10.3. Size suffixes

`.S8`, `.S16`, `.S32`, `.S64` (or `.8`, `.16`, `.32`, `.64`). Default - `.S64`. Spaces around the dot are allowed: `LOAD . S8` is normalized to `LOAD.S8`.

### 10.4. Labels and patches

- `label:` - a label at the current position.
- `label: <instruction>` - a label + an instruction.
- Patches for immediate fields are resolved at `Build()`: `targetAddr = baseAddress + offset(label)`.
- `baseAddress` must be a multiple of 8 (otherwise the immediate will be read at a different address than it was written at).

### 10.5. Sections and data

- Directives: `.data`/`.bss`/`.section .data`/`.section .bss` - data section; `.text`/`.code`/`.section .text`/`.section .code` - code section.
- Data directives (only inside `.data`): `.byte`/`db`, `.word`/`dw` (2), `.dword`/`dd` (4), `.quad`/`dq` (8), `.ascii`, `.asciz`/`.string`, `.zero`/`.space N`.
- Strings: `.byte "..."` allows escape sequences `\n \t \r \0 \\ \" \'`.
- Data section alignment - 8 bytes.

---

## 11. Encoding examples

### 11.1. `MOV r1, r2`

```
OpCode = 2   (0x02)
Reg1   = 1
Reg2   = 2
raw = 0x02 | (1 << 8) | (2 << 13)
    = 0x00004102
Bytes in memory (LE): 02 41 00 00
```

### 11.2. `LDI r1, 42`

```
OpCode = 5
Reg1   = 1
raw = 0x05 | (1 << 8) = 0x0105
Occupied: instr (4 bytes), padding (4), imm (8 bytes)
Bytes (base=0): 05 01 00 00 | 00 00 00 00 | 2A 00 00 00 00 00 00 00
```

### 11.3. `JMP label` (label at 0x100)

```
OpCode = 20 (0x14)
Size   = S64 (3) in bits 18–19
raw = 0x14 | (3 << 18) = 0x000C0014
Bytes (base=0, label=0x100): 14 00 0C 00 | 00 00 00 00 | 00 01 00 00 00 00 00 00
```

### 11.4. `LOAD.S32 r5, [0x10]`

```
OpCode = 3
Reg1   = 5
Size   = S32 (2)
raw = 0x03 | (5 << 8) | (2 << 18) = 0x00080503
Bytes: 03 05 08 00 | 00 00 00 00 | 10 00 00 00 00 00 00 00
```

### 11.5. `ADD r1, r2`

```
OpCode = 8
Reg1   = 1
Reg2   = 2
raw = 0x08 | (1 << 8) | (2 << 13) = 0x00004108
Bytes: 08 41 00 00
```

### 11.6. `CASTS.S16 r5`

```
OpCode = 44 (0x2C)
Reg1   = 5
Size   = S16 (1)
raw = 0x2C | (5 << 8) | (1 << 18) = 0x0004052C
Bytes: 2C 05 04 00
```

Disassembler: `CASTS.S16 r5` (previously - `UNKNOWN 0x2C`).

### 11.7. `ABORT SegmentationFault`

```
OpCode = 47 (0x2F)
Size   = S64 (3) in bits 18–19
raw = 0x2F | (3 << 18) = 0x000C002F
Occupied: instr (4 bytes), padding (4), imm (8 bytes)
Bytes (base=0): 2F 00 0C 00 | 00 00 00 00 | 01 00 00 00 00 00 00 00
```

The immediate is `BiosStatus.SegmentationFault` = 1.

### 11.8. `PROBE r1, r2`

```
OpCode = 48 (0x30)
Reg1   = 1
Reg2   = 2
raw = 0x30 | (1 << 8) | (2 << 13) = 0x00004130
Bytes in memory (LE): 30 41 00 00
```

---

## 12. Limitations and known implementation specifics

1. **`NOP` (0) as the "unknown opcode" marker** in `ProcessorFault` (`ProcessSimulationStatusSlow`). A debatable convention; if a real NOP fault appears, it will be impossible to distinguish it from an "empty" value.
2. **`WAKE` as an instruction in the body - no-op.** Waking from `HALT` is possible only via `EnqueueExternalCommand(OpCode.WAKE)` or `PortBus.WakeProcessor`.
3. **`InstructionLOAD`/`InstructionSTORE` do not return `AlignmentFault` for an invalid `OpCodeSize`** (there `default` -> `SegmentationFault` for LOAD and `AlignmentFault` for STORE); in practice `OpCodeSize` has exactly 4 values - `default` is unreachable.
4. **`InstructionDecoder.HasNeed64IntData` validates `opCode` against `OpCodeExtension.LastValue` (`PROBE`) and throws `ArgumentOutOfRangeException` for larger values.** Byte values outside the enum are therefore the consumer's concern: the disassembler, the snapshot and the bytecode scanner must check `OpCodeExtension.IsDefined()` (or the range) before calling it.
5. **`AssemblerParser` is not thread-safe.** The fields `_asm`, `_inDataSection`, `_pendingData`, `_pendingLabel`, `_currentLine` are instance-level. `StatementGenerator.GenerateInlineAsm` creates `new AssemblerParser()` for each `asm` block, but the contract is not documented.
6. **`EmitInstruction64WithLabel` validates `HasNeed64IntData`** in both `DirectAssembler` and `IRAssembler`; passing a non-immediate opcode is an `Asm_InvalidInstruction` error.
7. **`Processor.CurrentProcessorSnapshot` is non-throwing.** It reads through `MemoryBus.TryPeekInt32LE`/`TryPeekInt64LE`, which do not touch `_lastStatus`/`_faultData`, and guards unknown opcodes against `OpCodeExtension.LastValue`; a read failure becomes `FetchStatus`/`DataFault` in the snapshot instead of an exception.

---

## 13. Quick reference of conventions

| Convention | Value |
|------------|-------|
| Byte order | little-endian everywhere |
| Word format | `[7:0]=op, [12:8]=reg1, [17:13]=reg2, [19:18]=size, [31:20]=0` |
| Immediate | always 64 bits, 8-byte alignment after the instruction |
| Instruction length | 4 bytes (without immediate) or 12 bytes (with immediate) |
| Instruction fetch | checked read; `rIP` must be 4-byte aligned and `rIP + 4 <= RAM.Length` |
| Registers | 32 × 64 bits, `rIP` - address of the next instruction |
| Flags | updated only by `CMP` and `TEST` |
| Stack | 8-byte slots, `rSP` grows downward, `rHP` - upper heap boundary |
| Access error | `AlignmentFault` / `SegmentationFault`, not exceptions |
| Policy | `IProcessorPolicy.ShouldContinue` - last instance, `IProcessorPolicy.AllowUnsafeOpCodes` - permission to use unsafe opcodes |
| CASTZ/CASTS | 4-byte, size in DataSize, no immediate, do not change `rFL` |
| ABORT | 12-byte instruction (64-bit status immediate); returns the specified status |
| PROBE | 4-byte two-register instruction; no immediate; checks device presence only, always `Success` |

---

## Appendix A. Integer type overflow model in Nantuc C

### A.1. Canonical form

After any write to a variable or register, the value is reduced to the canonical form of its type via `CASTZ`/`CASTS`:

| Type | Size | Signed | Canonical in register |
|-----|:------:|:--------:|------------------|
| `byte` | S8 | no | `0 .. 255` (upper 56 bits zero) |
| `char` | S16 | yes | `−32768 .. 32767`, sign-extended to 64 bits |
| `short` | S16 | yes | `−32768 .. 32767`, sign-extended |
| `ushort` | S16 | no | `0 .. 65535` |
| `int` | S32 | yes | `−2^31 .. 2^31−1`, sign-extended |
| `uint` | S32 | no | `0 .. 2^32−1` |
| `long` | S64 | yes | `−2^63 .. 2^63−1` |
| `ulong` | S64 | no | `0 .. 2^64−1` |

> **`char` in Nantuc C is a 16-bit signed type (`S16`)**, not 8-bit as in standard C. Consequences:
> - `sizeof(char) == 2`
> - `char c = 120; c += 100;` -> `c == 220` (no wrap, fits in `int16`)
> - `char c = 32767; c += 1;` -> `c == −32768` (wraps at `S16`)

### A.2. Where casts are inserted (code generator `Nantuc.Compiler.C.CodeGenerator`)

| Event | Cast |
|---------|------|
| `LOAD[.size]` from memory | `LOAD` zero-extends -> **`CASTS.S<size>`** for signed types (otherwise a value of a signed type would end up "positive") |
| `STORE[.size]` to memory | `STORE` truncates by itself -> no cast needed |
| `x = value` (register variable) | after `MOV`/`ADD`/`INC` - **`CASTZ`/`CASTS`** |
| `x op= value`, `x++` | after the operation - **`CASTZ`/`CASTS`** in the home register |
| `(x = value)` / `(x op= value)` in an expression | after the operation - **`CASTZ`/`CASTS`** into `targetReg` |
| `arr[i] = value`, `*p = value`, `obj.f = value` | after load - **`CASTZ`/`CASTS`**; after the operation - **`CASTZ`/`CASTS`**; `STORE_IND` truncates |
| `arr[i]++`, `(*p)++`, `(obj.f)++` | after load and after `INC`/`DEC` - **`CASTZ`/`CASTS`** |
| Call-site: argument -> `r0..r3` | after generating the expression - **`CASTZ`/`CASTS`** to the parameter type |
| Prologue: parameter 4+ from pseudo-global | after `LOAD` - **`CASTZ`/`CASTS`** |
| `RETURN`: value in `r0` | before `JMP epilogue` / `END` - **`CASTZ`/`CASTS`** to the return type (for non-pointer scalar) |

### A.3. What is **not** cast

- **Intermediate arithmetic result.** C semantics: `byte + byte` yields `int`; `int + int` yields `int` with `S32` wrap-around; truncation occurs only on the **next** write.
- **`long`/`ulong`** - `S64`, `EmitCastToType` is a no-op for them.
- **Pointers and structures** - no cast is applied (canonical form is an 8-byte address).

### A.4. Examples

```c
byte b = 250;   b += 10;   // b == 4    (CASTZ.S8 after ADD)
byte b = 0;     b--;       // b == 255  (CASTZ.S8 after DEC)
char c = 32767; c += 1;    // c == -32768  (CASTS.S16 after ADD)
short s = 30000; s += 10000; // s == -25536 (CASTS.S16)
int  i = 0x7FFFFFFF; i += 1; // i == INT_MIN (CASTS.S32)
ushort u = 65535; u += 1;  // u == 0    (CASTZ.S16)
byte f() { return 300; }   // -> 44       (CASTZ.S8 before END/RET)
int  g(byte x) { return x; }
g(300);                    // x == 44    (CASTZ.S8 at call-site)
byte a[2]; a[0] = 250; a[0] += 10; // a[0] == 4 (CASTZ.S8 on load and on result)
```
