# Nantuc.Compiler - README

> Nantuc C -> Nantuc bytecode compiler: lexer, parser, AST, code generator with register coloring, assembler (two backends - direct and IR) and optimization infrastructure.
> [← Root](../README.md), [Common](../../src/Nantuc.Common/README.md), [Contracts](../../src/Nantuc.Contracts/README.md), [Kernel](../../src/Nantuc.Kernel/README.md)

## Table of Contents
- [About this module](#about-this-module)
- [Local project tree](#local-project-tree)
- [API](#api)
- [API examples](#api-examples)
- [Module proximity to the user](#module-proximity-to-the-user)
- [Special information](#special-information)
  - [AST node catalog](#ast-node-catalog)
  - [Narrow integer type overflow](#narrow-integer-type-overflow)
  - [Constness (`const`) - semantics and limitations](#constness-const---semantics-and-limitations)
  - [Labels, `goto`, and computed goto](#labels-goto-and-computed-goto)
  - [String literals (`"..."`)](#string-literals-)
  - [Inline asm operands](#inline-asm-operands)
  - [nanasm assembler: data sections](#nanasm-assembler-data-sections)
  - [Instruction format and `InstructionEncoder`](#instruction-format-and-instructionencoder)
  - [Diagnostics: `DiagnosticData` and AOT](#diagnostics-diagnosticdata-and-aot)
- [What to fix](#what-to-fix)

## About this module

`Nantuc.Compiler` is the frontend and backend of the Nantuc platform compiler. The frontend accepts Nantuc C source (a C subset: integer types, `struct`, pointers of any depth (`int**`, `***p`), arrays, `sizeof`, **labels, `goto`, and computed `goto *expr`**, `asm` blocks with optional operand lists, **`const` qualifiers**, **overflow semantics for narrow integers**), builds an AST, and generates bytecode through a two-stage scheme: code generator -> assembler -> 32-bit ISA words. The backend is two-tiered: either direct writing to a `MemoryStream` (`DirectAssembler`), or building a list of IR instructions (`IRAssembler`) with the possibility of IR optimizations.

The module depends on `Common` (`OpCode`/`RegType`/`OpCodeSize`/`InstructionDecoder`), `Contracts` (`OptimizationId`/`OptimizationLogEntry`/`IReadOnlyLogOptimization`) and `Diagnostics` (`ErrorReporter`/`ErrorCode`, **`DiagnosticData`**). It contains no `unsafe` code itself - `stackalloc` is used only in `DirectAssembler.Align8` (`byte[pad]`, 0–7 bytes) and `IRAssembler.Emit.PadTo` (`byte[PaddingChunkSize]`, 64 bytes; WAsm-safe).

Key roles of the module:
- Frontend: `Lexer` (`Nantuc.Compiler.C.Lexer`), `Parser` (partial, 6 files, `Nantuc.Compiler.C.Parser`), **`Nantuc.Compiler.C.AST`** - 34 AST nodes in separate files (`+` base `ASTNode` and `InlineAsmOperand.cs`, 36 files; `StructField` is declared in `StructDeclNode.cs`), `NantucCLanguageDefinition` (`Nantuc.Compiler.C`, file `MiniCLanguageDefinition.cs`), **`TokenTypeExtension`** (`Nantuc.Compiler.C.Lexer`).
- Code generator: `ExpressionGenerator` (partial, 14 files, `Nantuc.Compiler.C.CodeGenerator.Expression`), `StatementGenerator` (partial, 6 files + `StatementTypeResolver`, `Nantuc.Compiler.C.CodeGenerator.Statement`), `FunctionGenerator` (partial, 4 files + `ConstantEvaluator`/`LocalVarCollector`/`FunctionLabelCollector`, `Nantuc.Compiler.C.CodeGenerator.FunctionGen`), `RegisterAllocator` + `CfgBuilder`/`Liveness`/`InterferenceGraph`/`CoalescingColorer` + `VariableAccessAnalyzer` + `RegisterAllocationResult` (`Nantuc.Compiler.C.CodeGenerator.RegistersAlloc`), `FunctionAbiTable` + `FunctionContext` + `SaveDepthEstimator` + `VariableLayoutBuilder` (`Nantuc.Compiler.C.CodeGenerator.FunctionCtx`), `RegisterMap`, `InlineAsmAnalysis`, `VariableAccessor`, `GlobalMemoryManager`, `StringLiteralPool`, `CodeGenUtils`, `VarLocation`, `GlobalInfo` (`Nantuc.Compiler.C.CodeGenerator`), **overflow casts via `CASTZ`/`CASTS`**.
- DirectAssembler: `AssemblerBase` (abstraction, `Nantuc.Compiler.Asm.Base`), `DirectAssembler`/`NanasmLanguageDefinition` (`Nantuc.Compiler.Asm`), **`AssemblerParser` - partial of 5 files** (`Nantuc.Compiler.Asm.Parser`), **`IRAssembler` - partial of 3 files** (`Nantuc.Compiler.Asm.IR.Emitеer`), `AsmExtensions`/`InstructionEncoder` (`Nantuc.Compiler.Asm.Utils`), IR elements - `AsmItem`/`AsmLabel`/`AsmData`/`AsmInstruction`/`IOptimizerIRRule`/`IROptimizer` (`Nantuc.Compiler.Asm.IR`).
  **`AssemblerParser` supports `.data`/`.bss`/`.text`/`.code` sections and data directives** (`.byte`, `.word`, `.dword`, `.quad`, `.ascii`, `.asciz`, `.zero`).
- Optimizations: `AstOptimizer`, `IROptimizer` - framework with `IAstOptimizationRule`/`IOptimizerIRRule` interfaces (`Nantuc.Compiler.C.Optimizations` / `Nantuc.Compiler.Asm.IR`); **there are no concrete rules in this batch**.
- Struct layout: `StructLayout`, `FieldInfo` (`Nantuc.Compiler.C`) - each field is aligned to its natural alignment (1/2/4/8; pointers are fixed at 8/8), the total size is rounded to 8; `StructField` keeps `Type`/`PointerLevel`/`IsConst`/`IsPointedConst`/`PointedType` and computed `IsPointer`/`ValueType`; `Resolve` iteratively resolves dependencies and treats pointer fields as dependencies-free (self references and mutual pointers work).
- Auxiliary: **`WordRegexBuilder`** (`Nantuc.Compiler`, `internal static`) - a single point for building `\b(...)\b` regexes for `NanasmLanguageDefinition` and `NantucCLanguageDefinition`.

## Local project tree

```
Nantuc.Compiler/
├── Nantuc.Compiler.csproj            # net10.0, refs Common+Contracts+Diagnostics
├── README.md
├── README.ru.md
├── WordRegexBuilder.cs               # Nantuc.Compiler - \b(...)\b regex builder (Asm + Nantuc C)
│
├── Asm/                              # Backend (namespace Nantuc.Compiler.Asm)
│   ├── NanasmLanguageDefinition.cs   # MnemonicMap/RegisterMap/OpCodeSizeMap + FrozenSets/regexes
│   ├── Assembler.cs                  # DirectAssembler: direct write to MemoryStream + label patching
│   │
│   ├── Base/                         # Nantuc.Compiler.Asm.Base
│   │   ├── AssemblerBase.cs          # BaseAddress/ErrorReporter/SectionSize/DataSectionStart
│   │   └── DataRelocation.cs         # int Offset, string Label
│   │
│   ├── Parser/                       # Nantuc.Compiler.Asm.Parser
│   │   ├── AssemblerParser.cs        # fields, Assemble/Build, PendingData, [GeneratedRegex]
│   │   ├── AssemblerParser.Lexing.cs # ProcessLines/SplitStatements/sections/FlushPendingData;
│   │   │                             # NormalizeSizeExtension (GeneratedRegex, fast-path)
│   │   ├── AssemblerParser.Instructions.cs # ParseInstruction/SplitMnemonicAndSize/DispatchInstruction;
│   │   │                             # FormatR/FormatU/FormatIWithSize/FormatLDI/FormatJumpType/
│   │   │                             # FormatLOAD_STORE/FormatLOAD_IND_STORE_IND
│   │   ├── AssemblerParser.DataSection.cs # TryProcessDataDirective; TryAddIntegerData/StringData;
│   │   │                             # AddPendingData
│   │   └── AssemblerParser.Numbers.cs # ParseReg; TryParseSize; TryParseLong; ParseNumber; IsNumber;
│   │                                 # TryParseNumber; TryParseNumberOperand
│   │
│   ├── IR/                           # Nantuc.Compiler.Asm.IR
│   │   ├── AsmItem.cs                # base IR element
│   │   ├── AsmInstruction.cs         # auto-decodes fields via InstructionDecoder
│   │   ├── AsmLabel.cs               # label (Position)
│   │   ├── AsmData.cs                # data + alignment + optional DataRelocation list
│   │   ├── IOptimizerIRRule.cs
│   │   ├── IROptimizer.cs
│   │   │
│   │   └── Emitеer/                  # Nantuc.Compiler.Asm.IR.Emitеer
│   │       ├── IRAssembler.cs        # Emit*/MarkLabel/GetItems/Build (entry point)
│   │       ├── IRAssembler.Layout.cs # pass 1: ComputeLabelAddresses; AdvanceInstructionOffset
│   │       └── IRAssembler.Emit.cs   # pass 2: EmitItem/EmitInstructionItem/EmitDataItem/PadTo
│   │
│   └── Utils/                        # Nantuc.Compiler.Asm.Utils
│       ├── AsmExtensions.cs          # Emit* + EmitInstI on AssemblerBase
│       └── InstructionEncoder.cs     # Encode/Decode (incl. CASTZ/CASTS)
│                                     # + extension blocks on RegType/OpCode/OpCodeSize
│
└── C/                                # Frontend (namespace Nantuc.Compiler.C)
    ├── MiniCLanguageDefinition.cs    # class NantucCLanguageDefinition: keyword groups + regexes
    ├── StructLayout.cs               # Nantuc.Compiler.C - StructLayout (Dictionary), FieldInfo
    │
    ├── Lexer/                        # Nantuc.Compiler.C.Lexer
    │   ├── Lexer.cs                  # Tokenize(), positioning
    │   ├── Lexer.Trivia.cs           # whitespace and comments
    │   ├── Lexer.Literals.cs         # identifiers, numbers, strings, chars
    │   ├── Lexer.Operators.cs        # operators (table-driven parsing)
    │   ├── Token.cs                  # Token (Type/Value/Line/Column)
    │   ├── TokenType.cs              # enum TokenType (+ Arrow)
    │   └── TokenTypeExtension.cs     # extension(TokenType).AsText - switch without reflection
    │
    ├── Parser/                       # Nantuc.Compiler.C.Parser
    │   ├── Parser.cs                 # partial class Parser - fields, Parse(), Advance(), Expect()
    │   ├── Parser.TopLevel.cs        # struct / #include / extern / global / function
    │   ├── Parser.Declarations.cs    # ParseDeclSpec/ParseDeclarators/ParseVariableTail/ParseFunction
    │   ├── Parser.Expressions.cs     # ParseAssignment..ParsePrimary (13 precedence levels)
    │   ├── Parser.Literals.cs        # literals + escape expansion for strings (ParseStringText)
    │   └── Parser.Statements.cs      # ParseBlock/If/While/DoWhile/For/Return/Break/Continue/Goto/labels/Asm
    │
    ├── AST/                          # Nantuc.Compiler.C.AST
    │   ├── ASTNode.cs
    │   ├── ProgramNode.cs
    │   ├── StructDeclNode.cs         # + StructField record in the same file
    │   ├── FunctionNode.cs           # + ReturnIsPointer
    │   ├── ParameterNode.cs          # + IsConst/IsPointedConst
    │   ├── VariableNode.cs           # + IsConst/IsPointedConst
    │   ├── BlockNode.cs
    │   ├── IfNode.cs / WhileNode.cs / DoWhileNode.cs / ForNode.cs
    │   ├── ReturnNode.cs / BreakNode.cs / ContinueNode.cs
    │   ├── LabelNode.cs / GotoNode.cs / ComputedGotoNode.cs
    │   ├── LabelAddressNode.cs       # &&label -> label address (void*)
    │   ├── InlineAsmNode.cs          # AsmCode + Operands
    │   ├── InlineAsmOperand.cs       # input/output bridge or bare register lock
    │   ├── NumberNode.cs / IdentifierNode.cs
    │   ├── StringLiteralNode.cs      # "..." -> address of a static char[] (Text, Length)
    │   ├── AssignmentNode.cs         # Name, IndexExpr, LValue, CompoundOp
    │   ├── BinaryOpNode.cs / UnaryOpNode.cs / IncrementNode.cs
    │   ├── FunctionCallNode.cs / IndirectCallNode.cs
    │   ├── ArrayAccessNode.cs / AddressOfNode.cs / DereferenceNode.cs
    │   ├── MemberAccessNode.cs       # IsArrow
    │   ├── SizeofTypeNode.cs / SizeofExprNode.cs   # PointerLevel
    │   └── CastNode.cs                 # TypeName + PointerLevel
    │
    ├── CodeGenerator/                # Nantuc.Compiler.C.CodeGenerator
    │   ├── CodeGenUtils.cs           # sizes/alignment + T*/T** names + EmitCastToType
    │   ├── GlobalInfo.cs             # + IsSigned/PointedType
    │   ├── GlobalMemoryManager.cs    # registry of globals, IsSigned is computed
    │   ├── StringLiteralPool.cs      # "..." -> __str_N in .data, interning, UTF-16LE
    │   ├── RegisterMap.cs            # symbolic scratch roles + remapping around asm locks
    │   ├── InlineAsmAnalysis.cs      # collects registers mentioned by inline asm operands
    │   ├── VariableAccessor.cs       # load/store with canonicalization via CASTZ/CASTS
    │   ├── VarLocation.cs            # Type + PointedType (T*...) + IsSigned
    │   │
    │   ├── FunctionCtx/              # Nantuc.Compiler.C.CodeGenerator.FunctionCtx
    │   │   ├── FunctionContext.cs    # context + Registers/ReservedRegisters + ReturnSize/...
    │   │   ├── FunctionAbiTable.cs   # leaf / callee-saved classification, clobbers, saved regs
    │   │   ├── SaveDepthEstimator.cs # estimation of ExpressionSaveDepth from AST (pure function)
    │   │   └── VariableLayoutBuilder.cs # VarInfo -> VarLocation (stack/register)
    │   │
    │   ├── FunctionGen/              # Nantuc.Compiler.C.CodeGenerator.FunctionGen
    │   │   ├── FunctionGenerator.cs           # orchestrator
    │   │   ├── FunctionGenerator.DataSection.cs # data emission (globals + string literals + pseudo-params)
    │   │   ├── FunctionGenerator.Prologue.cs  # prologue + parameter marshaling
    │   │   ├── FunctionGenerator.Epilogue.cs  # epilogue
    │   │   ├── ConstantEvaluator.cs           # constant folding in initializers
    │   │   ├── LocalVarCollector.cs           # AST walk to collect local variables
    │   │   └── FunctionLabelCollector.cs      # validates function labels and assigns unique asm names
    │   │
    │   ├── RegistersAlloc/           # Nantuc.Compiler.C.CodeGenerator.RegistersAlloc
    │   │   ├── RegisterAllocator.cs           # orchestrator (public API): build CFG -> liveness -> color, spill loop
    │   │   ├── CfgBuilder.cs                  # AST -> basic blocks (IrInstruction, HasCall), RPO
    │   │   ├── Liveness.cs                    # LiveIn/LiveOut fixpoint over RPO
    │   │   ├── InterferenceGraph.cs           # interference + moves + spill cost (loop depth)
    │   │   ├── CoalescingColorer.cs           # simplify/freeze/coalesce/spill, preferred/forbidden colors
    │   │   ├── VariableAccessAnalyzer.cs      # AST walkers (def/use, address-taken)
    │   │   └── RegisterAllocationResult.cs    # VarToRegister + UsedRegisters + ElideCopies/DeadAfterUse
    │   │
    │   ├── Expression/               # Nantuc.Compiler.C.CodeGenerator.Expression
    │   │   ├── ExpressionGenerator.cs            # root + GenerateExpression(expr[, targetReg])
    │   │   ├── ExpressionGenerator.Arrays.cs     # ArrayAccess/StoreR0ToArrayElement
    │   │   ├── ExpressionGenerator.Assignment.cs # GenerateAssignmentExpr + CheckConstTarget
    │   │   ├── ExpressionGenerator.Binary.cs     # GenerateBinaryOp + logical/compare
    │   │   ├── ExpressionGenerator.Calls.cs      # FunctionCall/IndirectCall + call-site casts
    │   │   ├── ExpressionGenerator.Cast.cs       # casts (+ no-op for pointer casts)
    │   │   ├── ExpressionGenerator.Conditions.cs # GenerateCondition (&&/||, comparisons, bool context)
    │   │   ├── ExpressionGenerator.Helpers.cs    # SaveRegToStack/RestoreRegFromStack + IsSimpleOperand/IsCanonicalValue
    │   │   ├── ExpressionGenerator.Increment.cs  # GenerateIncrement (+ step for pointer lvalues)
    │   │   ├── ExpressionGenerator.MemberAccess.cs # GenerateMemberAddress + arrow/dot
    │   │   ├── ExpressionGenerator.PointerOps.cs # & / * + pointed-type resolver (T*, T**)
    │   │   ├── ExpressionGenerator.Signedness.cs # IsExpressionSigned
    │   │   ├── ExpressionGenerator.Sizeof.cs     # SizeofType/SizeofExpr (via resolver)
    │   │   └── ExpressionGenerator.Unary.cs      # GenerateUnaryOp (-, !, ~)
    │   │
    │   └── Statement/                # Nantuc.Compiler.C.CodeGenerator.Statement
    │       ├── StatementGenerator.cs             # root + switch over nodes
    │       ├── StatementGenerator.Assignments.cs # GenerateAssignment + register fast paths
    │       ├── StatementGenerator.CompoundAssignments.cs # x op= / arr[i] op= / *p op= / obj.f op=
    │       ├── StatementGenerator.ControlFlow.cs # If/While/DoWhile/For/Break/Continue/Return
    │       ├── StatementGenerator.Declarations.cs # local declarations + init
    │       ├── StatementGenerator.InlineAsm.cs   # inline asm operands: bridges/locks + AssemblerParser
    │       └── StatementTypeResolver.cs          # IsArrayElemSigned/IsPointedSigned/IsFieldSigned
    │
    └── Optimizations/                # Nantuc.Compiler.C.Optimizations
        ├── AstOptimizer.cs           # + OptimizationResult (IRogOptimization)
        ├── IAstOptimizationRule.cs
        └── ILogOptimization.cs       # IRogOptimization - log contract (name of the file is historical)
```

Organization notes:
- The frontend (`C/*`) knows about bytecode via `OpCode`/`RegType`/`OpCodeSize`, but not about `DirectAssembler`/`IRAssembler` - the code generator works through `AssemblerBase`-extension methods from `Utils/AsmExtensions.cs`/`Utils/InstructionEncoder.cs`.
- **AST nodes are moved to a separate namespace `Nantuc.Compiler.C.AST` and physically split across files in `C/AST/`** (one node per file; base `ASTNode.cs`, `InlineAsmOperand.cs` is not an AST node, and `StructField` is declared in `StructDeclNode.cs`).
- **`Lexer` is split into the `C/Lexer/` folder** (`Nantuc.Compiler.C.Lexer`): `Lexer` + 3 partials + `Token` + `TokenType` + `TokenTypeExtension`.
- **`Parser` is a partial class of 6 files in `C/Parser/`** (`Nantuc.Compiler.C.Parser`). The public API is single - `Parse()`; partial splitting is only for readability.
- **`ExpressionGenerator` is a partial class of 14 files in `CodeGenerator/Expression/`** (`Nantuc.Compiler.C.CodeGenerator.Expression`). **`StatementGenerator` is a partial class of 6 files in `CodeGenerator/Statement/`** (`Nantuc.Compiler.C.CodeGenerator.Statement`) + `StatementTypeResolver.cs`. The split was made for XML documentation and navigation; API methods have not changed.
- **`FunctionGenerator` is a partial class of 4 files in `CodeGenerator/FunctionGen/`** (`Nantuc.Compiler.C.CodeGenerator.FunctionGen`): orchestrator + DataSection + Prologue + Epilogue; helper classes in the same folder: `ConstantEvaluator`, `LocalVarCollector`.
- **`FunctionContext`/`FunctionAbiTable`/`SaveDepthEstimator`/`VariableLayoutBuilder` are in `CodeGenerator/FunctionCtx/`** (`Nantuc.Compiler.C.CodeGenerator.FunctionCtx`); `RegisterMap`/`InlineAsmAnalysis` are in `CodeGenerator/` (`Nantuc.Compiler.C.CodeGenerator`).
- **`RegisterAllocator`/`CfgBuilder`/`Liveness`/`InterferenceGraph`/`CoalescingColorer`/`VariableAccessAnalyzer`/`RegisterAllocationResult` are in `CodeGenerator/RegistersAlloc/`** (`Nantuc.Compiler.C.CodeGenerator.RegistersAlloc`).
- Two backends: `DirectAssembler` (direct, `MemoryStream` + `BinaryWriter`) and `IRAssembler` (list of `AsmItem`). `AssemblerParser` works with either through `AssemblerBase`.
- **`AssemblerParser` is a partial class of 5 files in `Asm/Parser/`** (`Nantuc.Compiler.Asm.Parser`): `AssemblerParser.cs` (fields, `Assemble`/`Build`, `PendingData`, `[GeneratedRegex]`), `.Lexing.cs` (lines/comments/sections + `NormalizeSizeExtension` + `FlushPendingData`), `.Instructions.cs` (mnemonic parsing + `Format*` helpers), `.DataSection.cs` (data directives), `.Numbers.cs` (registers/numbers). Public API - `Assemble(...)`/`Build(...)`.
- **`IRAssembler` is a partial class of 3 files in `Asm/IR/Emitеer/`** (`Nantuc.Compiler.Asm.IR.Emitеer`): `IRAssembler.cs` (Emit*/MarkLabel/GetItems/Build), `.Layout.cs` (pass 1: `ComputeLabelAddresses`), `.Emit.cs` (pass 2: `EmitItem`/`EmitInstructionItem`/`EmitDataItem`/`PadTo`/`ResolveJumpTarget`).
- Optimizations: `AstOptimizer` (AST-level) and `IROptimizer` (IR-level) - both are frameworks waiting for concrete rules.
- **`TokenTypeExtension.AsText`** - the only place where `TokenType` is turned into a string; used everywhere in diagnostics instead of `Enum.ToString()` (AOT-safe, no reflection, no boxing).
- **`WordRegexBuilder`** (`Nantuc.Compiler`, `internal static`) - a single point for building `\b(...)\b` patterns; used by `NanasmLanguageDefinition` and `NantucCLanguageDefinition` so that the shapes do not diverge.
- **`NanasmLanguageDefinition.MnemonicMap`/`RegisterMap`/`OpCodeSizeMap`/`SectionDirectives`/`DataDirectives`** (and derived `Mnemonics`/`Registers`/`OpCodeSizes`/`Directives` + regexes) - the source of truth for Nanasm scripts.

## API

### General picture

| Type | Namespace | Kind | Purpose |
|---|---|---|---|
| `ASTNode` + 34 successors | `C.AST` | `abstract class` / `class` | AST hierarchy. Full catalog - in the [AST node catalog](#ast-node-catalog) section |
| `InlineAsmOperand` / `StructField` | `C.AST` | `sealed class` / `sealed record` | Inline asm operand (`Register`, `Value`, `OutputVariable`, `IsInput`/`IsOutput`/`IsLock`); struct field metadata (`Type`, `Name`, `PointerLevel`, const flags, `IsPointer`, `ValueType`) |
| `Lexer` | `C.Lexer` | `partial class` | Tokenization; `Token`, `TokenType`; **3-character operators `<<=`/`>>=`**; `**`/`!!` are two tokens (no merged operator) |
| `TokenTypeExtension` | `C.Lexer` | `static class` | `extension(TokenType).AsText` - manual switch, AOT-safe |
| `Parser` | `C.Parser` | `partial class` (6 files) | Recursive descent -> `ProgramNode`; **`ParseDeclSpec` -> `(type, pointerLevel, prefixConst, ptrConst)`** (`int**`), **`ParseFunction(..., isReturnPointer)`** |
| `NantucCLanguageDefinition` | `C` (file `MiniCLanguageDefinition.cs`) | `static class` | `ControlFlowKeywords`/`TypeAndStorageKeywords`/`Keywords` (`FrozenSet`); `Punctuation`/`Operators` (`FrozenSet<char>`); `KeywordRegex`/`ControlFlowRegex`/`TypeAndStorageRegex` |
| `StructLayout` / `FieldInfo` | `C` | `class` / `record` | Struct layout; `_fields` - `Dictionary<string, FieldInfo>` |
| `WordRegexBuilder` | `Nantuc.Compiler` | `internal static class` | `Build(FrozenSet<string>, RegexOptions = RegexOptions.None)` -> `\b(...)\b` regex (AOT-safe, without `Compiled`) |
| `CodeGenUtils` | `C.CodeGenerator` | `static class` | `GetSizeForType`/`GetSizeInBytes`/`IsPrimitiveType`/`IsSignedType`; **`IsPointerTypeName`/`PeelPointer`/`PointerLevel`/`MakePointer`** (`int*`, `int**`); extension `EmitCastToType`, `EmitMultiplyByConstant(reg, multiplier, scratch)` |
| `VariableAccessor` | `C.CodeGenerator` | `class` | `LoadToRegister`/`StoreFromRegister` with **`EmitCastToType`** after LOAD and (unless `alreadyCanonical`) after MOV to the home register |
| `GlobalMemoryManager` | `C.CodeGenerator` | `class` | `Allocate`/`Contains`/`GetInfo`/`GetLabel`; **`IsSigned` is computed in `Allocate`** |
| `GlobalInfo` | `C.CodeGenerator` | `struct` | Global metadata; **`IsSigned`**, `PointedType` (may end with `*`) |
| `VarLocation` | `C.CodeGenerator` | `class` | Variable metadata; `Type` (base name) + `PointedType` (`int**p` -> `"int*"`) + **`IsSigned`** |
| `FunctionContext` | `C.CodeGenerator.FunctionCtx` | `class` | `Create(...)` -> `VarMap`, `TotalLocalSize`, `SaveAreaSize`, `UsedRegisters`, `Registers`, `ReservedRegisters`; **`ReturnSize`/`ReturnIsSigned`/`ReturnIsVoid`**, **`VarLocation.IsSigned`**, `Abi`, `UserLabels` (label -> unique asm name) |
| `FunctionAbiTable` | `C.CodeGenerator.FunctionCtx` | `internal sealed class` | `Build(functions, contexts)`: leaf classification, direct/indirect clobbers, saved registers; `IsLeaf`, `GetClobbersForDirect`, `GetSavedRegisters`, `IndirectClobbers` |
| `RegisterMap` | `C.CodeGenerator` | `sealed class` | Symbolic scratch roles (`Scratch0..Scratch4` -> `r22..r26`, `AddrScratch` -> `r27` by default), fixed `ReturnReg = r0` / `Arg(i) = r0..r3`; `Create(locked, out extraReserved)` remaps scratched roles and reserves replacements |
| `InlineAsmAnalysis` | `C.CodeGenerator` | `internal static class` | `CollectReservedRegisters(body)` - all registers mentioned by inline asm operands (bridges and bare locks) |
| `SaveDepthEstimator` | `C.CodeGenerator.FunctionCtx` | `static class` | `Estimate(ASTNode)` (public) and internal `Estimate(ASTNode, functions)` - maximum `ExpressionSaveDepth`; mirrors `IsSimpleOperand` and direct/indirect call save decisions |
| `VariableLayoutBuilder` | `C.CodeGenerator.FunctionCtx` | `internal static class` | `VarInfo` -> `VarLocation` (register or stack); computes `Type`/`TypeSize`/`IsSigned`/`StructTypeName` |
| `ExpressionGenerator` | `C.CodeGenerator.Expression` | `partial class` (14 files) | Expression generation into an explicit `targetReg` (`GenerateExpression(expr)` is a wrapper over `RegisterMap.Default.Scratch0`); registers are addressed via `Regs` (`FunctionContext.Registers`), **`GenerateAssignmentExpr` with 4 lvalue branches**, **`CheckConstTarget`** (internal), **overflow casts**, **pointer resolver (`T*`, `T**`)** |
| `StatementGenerator` | `C.CodeGenerator.Statement` | `partial class` (6 files) | Statement generation; **calls `_exprGen.CheckConstTarget`**; **overflow casts on all lvalues**; register fast paths; inline asm bridges/locks; labels -> `MarkLabel`, `goto` -> `EmitJmp`, `goto *expr` -> `JMP_IND` |
| `StatementTypeResolver` | `C.CodeGenerator.Statement` | `static class` | `IsArrayElemSigned`/`IsPointedSigned`/`IsFieldSigned`; `GetPointedSize`/`GetPointed` delegate to `ExpressionGenerator.ResolvePointedType`; `ResolveRootStructType` understands `(*p).f`/`(*pp)->f` |
| `FunctionGenerator` | `C.CodeGenerator.FunctionGen` | `partial class` (4 files) | `Generate(ProgramNode)`: contexts + ABI table pre-pass, then code; prologue/epilogue; **parameter marshalling via `r0..r3` and pseudo-globals**, only if `main` exists emits `EmitJmp("func_main")`; `FunctionLabelCollector` validates labels and assigns unique asm names |
| `ConstantEvaluator` | `C.CodeGenerator.FunctionGen` | `internal static class` | `Evaluate(ASTNode, structTable, er)` - constant folding for the data section |
| `LocalVarCollector` | `C.CodeGenerator.FunctionGen` | `internal static class` | `Collect(BlockNode)` -> `Dictionary<string, VariableNode>` |
| `FunctionLabelCollector` | `C.CodeGenerator.FunctionGen` | `internal static class` | `Collect(func, getAsmLabel, er)` -> label-to-asm-name map; function scope, duplicate/undefined diagnostics |
| `RegisterAllocator` | `C.CodeGenerator.RegistersAlloc` | `static partial class` | `AllocateRegisters(func, localVars, structTable, extraReserved?)` -> `RegisterAllocationResult`; default home pool `r0..r21` (scratch `r22..r27` + specials reserved); preferred colors for params 0..3, call-clobbered variables forbidden `r0..r3`; pipeline `CfgBuilder` -> `Liveness` -> `InterferenceGraph` -> `CoalescingColorer` + spill loop |
| `CfgBuilder` | `C.CodeGenerator.RegistersAlloc` | `internal sealed class` | AST -> basic blocks (`IrInstruction`: defs/uses/IsCopy/HasCall/LiveOut), `goto`/computed-goto edges, RPO order; inline asm operands contribute uses/defs |
| `Liveness` | `C.CodeGenerator.RegistersAlloc` | `internal static class` | `Run(rpo, tracked)` - `LiveIn`/`LiveOut` fixpoint over RPO |
| `InterferenceGraph` | `C.CodeGenerator.RegistersAlloc` | `internal sealed class` | Adjacency + moves + spill cost (baseline 0.01, +4 per use / +3 per def, scaled by `10^loopDepth`); copy coalescing only for identical type keys |
| `CoalescingColorer` | `C.CodeGenerator.RegistersAlloc` | `internal sealed class` | simplify/freeze/coalesce/spill coloring with optional `preferredColors`/`forbiddenColors`; result `Color`/`Spills`/`CoalescedCount` |
| `VariableAccessAnalyzer` | `C.CodeGenerator.RegistersAlloc` | `internal static class` | `CollectAddressTakenVars` - names `x` with `&x` (def/use analysis now lives in `CfgBuilder`) |
| `RegisterAllocationResult` | `C.CodeGenerator.RegistersAlloc` | `class` | `VarToRegister`, `UsedRegisters`, `ElideCopies`, `DeadAfterUse`, `SpillCount`, `CoalescedCount` |
| `AstOptimizer` | `C.Optimizations` | `class` | `Add`/`Insert`/`Remove`/`Optimize(ProgramNode)` -> `IEnumerable<IReadOnlyLogOptimization>` |
| `IAstOptimizationRule` / `IRogOptimization` | `C.Optimizations` | `interface` | Rule contract / log contract (`IRogOptimization : IReadOnlyLogOptimization` from `Nantuc.Contracts`) |
| `OptimizationResult` | `C.Optimizations` (file `AstOptimizer.cs`) | `class : IRogOptimization` | Simple log implementation |
| `AssemblerBase` | `Asm.Base` | `abstract class` | `Build`/`EmitInstruction`/`EmitInstruction64`/`EmitInstruction64WithLabel`/`EmitJump`/`EmitJumpToAbsolute`/`MarkLabel`/`EmitData(label,data,relocations)` (+ 2-arg convenience); properties `BaseAddress`/`ErrorReporter`/`CodeSectionSize`/`DataSectionStart`/`DataSectionSize` |
| `DataRelocation` | `Asm.Base` | `readonly record struct` | `int Offset, string Label` |
| `DirectAssembler` | `Asm` (file `Assembler.cs`) | `class : AssemblerBase` | Direct write; `_patches` (jumps + data relocations); `DataSection*`/`CodeSectionSize` in `Build()` |
| `AssemblerParser` | `Asm.Parser` | `partial class` (5 files) | `Assemble(code, baseAddress, ErrorReporter)`, `Build(code, asm)`, `Assemble(code, asm, allowDataSection = false)`; sections `.data`/`.bss`/`.text`/`.code`; **`FormatIWithSize` for `CASTZ`/`CASTS`**; `PendingData` (Label/Data/Relocations); `[GeneratedRegex]` for `NormalizeSizeExtension`; `.quad label` relocations |
| `NanasmLanguageDefinition` | `Asm` | `static class` | `MnemonicMap`/`RegisterMap`/`OpCodeSizeMap` (`FrozenDictionary`), `SectionDirectives`/`DataDirectives` (`FrozenSet`), derived `Mnemonics`/`Registers`/`OpCodeSizes`/`Directives`; `MnemonicRegex`/`RegisterRegex`/`OpCodeSizeRegex`/`DirectiveRegex` without `Compiled` |
| `IRAssembler` | `Asm.IR.Emitеer` | `partial class : AssemblerBase` (3 files) | public `GetItems()`, two-pass `Build()`, padding `AsmData`; data relocations resolved in `EmitDataItem`; `PadTo` uses `stackalloc byte[64]` |
| `AsmItem`/`AsmLabel`/`AsmData`/`AsmInstruction` | `Asm.IR` | `class` | IR elements (each in its own file); `AsmInstruction` auto-decodes fields via `InstructionDecoder`; `AsmData` has optional `Relocations` |
| `IOptimizerIRRule` | `Asm.IR` | `interface` | `TryOptimize(items, index, passCount, out newIndex)`, `GetLogs()`, `Clear()` |
| `IROptimizer` | `Asm.IR` | `class` | `Optimize(items, maxPasses = 5)` - up to a fixed point; `Clear()` on entry |
| `InstructionEncoder` | `Asm.Utils` | `static class` | `Encode`/`EncodeR`/`EncodeI`/`EncodeU`/`EncodeJ` + `EncodeLDI`/...; **`Decode(uint)`** with cases for `CASTZ`/`CASTS`; extension blocks |
| `AsmExtensions` | `Asm.Utils` | `static class` | `EmitMov`/.../`EmitJmpInd`/`EmitInstI`/`EmitInstR`/`EmitInstU`/`EmitInstJ`/`EmitInstWithData`/`EmitInstWithLabel`, `EmitJb`/`EmitJa` |

### Frontend

**`Lexer(source, ErrorReporter, fileName)`** (`Nantuc.Compiler.C.Lexer`) - `Tokenize() -> List<Token>`. Supports `//`/`/* */`, hex (`0x`), char/string literals, `->` as a separate `TokenType.Arrow`. **3-character operators `<<=`/`>>=` are recognized in `ReadOperator` before checking for 2-character ones** - otherwise `x >>= 1` is split into `>>` + `=` and fails in `Parser.ParseAssignment`. `**` and `!!` are **not** separate tokens (two consecutive one-character operations) - that is what makes `int **p`, `**p` and `!!x` parse. `Peek(offset = 1)` - the only lookahead. Split across `C/Lexer/` (`Lexer.cs` + `.Trivia.cs` + `.Literals.cs` + `.Operators.cs` + `Token.cs` + `TokenType.cs` + `TokenTypeExtension.cs`).

**`Parser(tokens, ErrorReporter, fileName)`** (`Nantuc.Compiler.C.Parser`) - `partial class` of 6 files in `C/Parser/`. Public contract - `Parse() -> ProgramNode` (namespace `Nantuc.Compiler.C.AST`); the rest of the methods are `private`/`internal`, distributed across partials:
- `Parser.cs` - root (constructor, fields, `Parse()`, `Advance()`, `Expect()`).
- `Parser.TopLevel.cs` - `Parse()`: `struct`, `#include`, `extern`, functions, globals; `_structNames` is populated as they are encountered.
- `Parser.Declarations.cs` - `ParseDeclSpec` (returns `pointerLevel`, so `int p`/`int *p`/`int **p`) / `ParseDeclarators` / `ParseVariableTail` / `ParseFunction(type, name, isReturnPointer)`.
- `Parser.Expressions.cs` - `ParseAssignment` -> `ParseLogicalOr` -> `ParseLogicalAnd` -> `ParseBitwiseOr`/`Xor`/`And` -> `ParseEquality` -> `ParseRelational` -> `ParseShift` -> `ParseAdditive` -> `ParseMultiplicative` -> `ParseUnary` -> `ParsePrimary`.
- `Parser.Statements.cs` - `ParseBlock`/`ParseBody`/`ParseIf`/`ParseWhile`/`ParseDoWhile`/`ParseFor`/`ParseReturn`/`ParseBreak`/`ParseContinue`/`ParseGoto`/`ParseLabel`/`ParseInlineAsm` (optional operand list + duplicate-register validation). Empty statements (`;`) are skipped; `label:` and `goto *expr;` are recognized here.
- `Parser.Literals.cs` - `ParseStringText` (escape expansion -> `string`), `ParseStringToNodes` (`char s[] = "..."`), `ParseStringAtom` (`"..."` as an expression), `ParseCharLiteral`/`ParseHexChar`.

`Parse` handles:
- `struct Name { ... };` - `_structNames` is populated as they are encountered; both `Name` and `struct Name` are supported.
- `#include "path"` - added to `IncludesList`.
- `extern <type> <name>(<params>);` - `FunctionNode` with `IsExternal = true`, `Body = null!`.
- Functions and global variables via `ParseDeclSpec`/`ParseDeclarators`.
- `asm { ... }` - `InlineAsmNode` with the text; `asm (operands) { ... }` - the same node plus `Operands` (`InlineAsmOperand` list; see [Inline asm operands](#inline-asm-operands)); optional trailing `;` is consumed.
- `label:` - `LabelNode`; `goto name;` - `GotoNode`; `goto *expr;` - `ComputedGotoNode`; `&&label` in `ParseUnary` - `LabelAddressNode` (GNU C labels as values). Binary `&&` remains logical AND.
- Postfix `++`/`--`, `.`/`->`, `[i]`, `(args)` - in the `ParsePrimary` loop (in `Parser.Expressions.cs`).
- `sizeof` - in `ParseUnary`, including `sizeof(const T)`, `sizeof(const T*)` and any depth: `sizeof(int**)`.
- `const` qualifiers - `ParseDeclSpec`.
- **`ParseFunction(type, name, isReturnPointer)` - `isReturnPointer` is passed into `FunctionNode.ReturnIsPointer`** (needed for the overflow cast of `return`).
- **Casts to primitives** - expressions like `(byte)300` will round it to `44`; `*(int*)e` is supported (dereference of a cast), casts to user-defined structs are not supported

**AST hierarchy (`Nantuc.Compiler.C.AST`)** - 34 node classes (+ the abstract `ASTNode`, plus `InlineAsmOperand.cs`, 36 files in `C/AST/`; `StructField` is declared in `StructDeclNode.cs`), split across files. The base `ASTNode` - the only abstract property is `NameNode` (`=> nameof(XxxNode)`). `StructDeclNode.Fields` is `List<StructField>` (positional record: `Type`, `Name`, `PointerLevel`, `IsConst`, `IsPointedConst`, `PointedType`, computed `IsPointer`/`ValueType`). `AssignmentNode` contains `LValue`, `CompoundOp`, `IndexExpr`. `VariableNode` contains `StructTypeName`, `IsPointer`/`PointedType`/`IsArray`/`ArraySize`/`ArrayInitializer` + `IsConst`/`IsPointedConst`. `ParameterNode` + `IsConst`/`IsPointedConst` (no `StructTypeName`). `InlineAsmNode` has `AsmCode` + `List<InlineAsmOperand> Operands`; `InlineAsmOperand` has `Register`, `Value`, `OutputVariable`, computed `IsInput`/`IsOutput`/`IsLock`. **`FunctionNode` - `LocalSize`, `IsExternal`, `ReturnIsPointer`**. Label nodes: `LabelNode(Name)`, `GotoNode(Target)`, `ComputedGotoNode(Target)`, `LabelAddressNode(Label)`.

**`TokenTypeExtension`** (`Nantuc.Compiler.C.Lexer`) - `extension(TokenType).AsText` returns a human-readable name via a manual `switch`, without `Enum.ToString()`. Used in all parser messages - **AOT-safe, without reflection, without boxing**.

**`NantucCLanguageDefinition`** (`Nantuc.Compiler.C`, file `MiniCLanguageDefinition.cs`) - `ControlFlowKeywords`/`TypeAndStorageKeywords`/`Keywords` (`FrozenSet`), `Punctuation`/`Operators` (`FrozenSet<char>`), `KeywordRegex`/`ControlFlowRegex`/`TypeAndStorageRegex` built via `WordRegexBuilder`.

**`WordRegexBuilder`** (`Nantuc.Compiler`, `internal static`) - `Build(FrozenSet<string>, RegexOptions = RegexOptions.None)` -> `new($@"\b({string.Join("|", words)})\b", options)`. A single point for `NanasmLanguageDefinition` and `NantucCLanguageDefinition`; **intentionally without `[GeneratedRegex]`** so as not to hardcode the pattern (see the drift history in `NantucCLanguageDefinition`).

### Code generator

**`FunctionGenerator.Generate(ProgramNode)`** (`Nantuc.Compiler.C.CodeGenerator.FunctionGen`) - sequence:
1. `GlobalMemoryManager` + `Allocate` for all `GlobalVarNodes`, `IsConst`/`IsPointedConst`/`IsSigned` are computed automatically.
2. `_functionTable` is filled from `FunctionNodes`.
3. Pre-pass for every non-external function: `LocalVarCollector.Collect(f.Body)` and `FunctionContext.Create(f, localVarNodes, _structTable, _erRep, _functionTable)` -> `_contexts` (all contexts exist before code generation, so ABI and SaveDepth can see the whole program).
4. `FunctionAbiTable.Build(program.FunctionNodes, _contexts)` -> `_abi`; every context gets `Abi`.
5. `MarkLabel("__global_init")` + `GenerateGlobalInit`: runtime initialization of scalar/pointer globals and pointer array initializers (`Scratch0`/`AddrScratch`); a struct initializer throws `NotSupported`; non-pointer array initializers are written directly into data by `EmitDataSection`.
6. If a function named `main` exists - `EmitJmp("func_main")`.
7. `GenerateFunction` for each non-external function: `FunctionLabelCollector.Collect` validates labels and assigns each a unique assembly name, then prologue -> `GenerateBlock(body, isFunctionBody: true)` -> epilogue.
8. `EmitDataSection`: `EmitGlobalVariablesData` (zeroed/aligned globals, constant non-pointer array initializers), `EmitStringLiteralData`, `EmitExtraParameterSlots` (pseudo-globals `__param_<func>_<name>` for parameters 4+).

**`FunctionContext.Create`** (`Nantuc.Compiler.C.CodeGenerator.FunctionCtx`) - computes:
- `VarMap`: `VarLocation` for each parameter and local variable, including `Type` (base name), `PointedType` (`int**p` -> `"int*"`) and **`IsSigned`** (for non-pointer, non-struct) - via `VariableLayoutBuilder.Build`.
- `TotalLocalSize` - total size of stack variables, aligned to 8.
- `Registers` (`RegisterMap` with scratch-role remapping), `ReservedRegisters` (default scratch/specials + locked registers + remapped scratch replacements) and `Allocation` (`RegisterAllocationResult`).
- `SaveAreaSize = estimate == 0 ? 0 : (estimate + 1) * 8`, where `estimate = SaveDepthEstimator.Estimate(body, functionTable)`; no slot is reserved when no save area is needed.
- `UsedRegisters` - distinct register homes from `VarMap` (`IsRegister` values), not every register named by the allocator (spilled variables and unused colors do not appear).
- **`ReturnSize`/`ReturnIsSigned`/`ReturnIsVoid`** - for the cast of `return` in `GenerateReturn`.
- `UserLabels` - label-to-assembly-name map filled by `FunctionLabelCollector` before code generation; a separate namespace from `VarMap`.

**`SaveDepthEstimator`** (`Nantuc.Compiler.C.CodeGenerator.FunctionCtx`) - a pure function: public `Estimate(ASTNode?) -> int` and internal `Estimate(ASTNode?, IReadOnlyDictionary<string, FunctionNode>?)`; for each node returns an estimate of the maximum `ExpressionSaveDepth` depth. Each `SaveSlot` in the switch corresponds to one simultaneously occupied save slot (see `ExpressionGenerator.SaveRegToStack`). The estimate mirrors codegen decisions: simple operands (`ExpressionGenerator.IsSimpleOperand`: number/string/`sizeof`/identifier/`&identifier`/cast of simple) do not consume a save slot; comparisons hold a slot only for a non-simple left operand, binary ops only for a non-simple right; direct calls named in the function table avoid argument save slots when all register arguments are simple, unknown/indirect calls are conservative. Easy to test separately (`ExpressionSaveDepth` must cover every new AST node).

**`VariableLayoutBuilder`** (`Nantuc.Compiler.C.CodeGenerator.FunctionCtx`) - `internal static class`. `Build(VarInfo, stackOffset, allocation, structTable, er, out consumedBytes)` -> `VarLocation`. Logic: if the variable is a scalar/non-array/non-struct and `RegisterAllocator` gave a register -> `MakeRegisterLocation`; otherwise -> `MakeStackLocation` (with `Type`/`TypeSize`/`StructTypeName`/`IsSigned`/`PointedType`).

**`RegisterAllocator.AllocateRegisters`** (`Nantuc.Compiler.C.CodeGenerator.RegistersAlloc`) - CFG + liveness + coalescing coloring:
- Candidates = params/locals that are not arrays, not pointers, not structs; **variables whose address is taken (`&x`) are excluded** (`VariableAccessAnalyzer.CollectAddressTakenVars`).
- Default reserved set = default scratch pool `r22..r27` (`RegisterMap.ScratchRegisters`) + `rFL`, `rSP`, `rHP`, `rIP`; the default home pool is **`r0..r21` (22 registers)**. `extraReserved` (inline asm locks + remapped scratch replacements) is added on top, so a function with locks can have fewer colors.
- Preferred colors: parameter `i` (for `i = 0..3`) prefers its incoming ABI register `r0..r3`. Forbidden colors: `CollectCallClobberedVariables` returns variables used by an instruction with `HasCall` or live across it (in `LiveOut` and not defined there); they may not be colored `r0..r3`.
- Pipeline: `CfgBuilder.Build(func)` (basic blocks + RPO + `goto`/computed-goto edges; `IrInstruction` tracks `HasCall` and inline asm operand uses/defs) -> `Liveness.Run` (LiveIn/LiveOut fixpoint) -> `InterferenceGraph.Build` (adjacency + moves + spill cost) -> `CoalescingColorer.Run(preferredColors, forbiddenColors)` (simplify/freeze/coalesce/spill). `goto L` adds an edge to the block of label `L`; `goto *expr` adds edges to every label in the function whose address is taken via `&&label`. Liveness runs to a fixed point on irreducible graphs, so labels inside loops and non-structured jumps are covered.
- Spill loop: spilled variables are removed from the tracked set and the pipeline is repeated for the rest.
- Returns `RegisterAllocationResult`: `VarToRegister`, `UsedRegisters`, `ElideCopies` (coalesced copies), `DeadAfterUse`, `SpillCount`, `CoalescedCount`.

**ABI and register allocation** (`FunctionAbiTable`, `FunctionContext`, `FunctionGenerator.Prologue/Epilogue`, `ExpressionGenerator.Calls`, `RegisterMap`):
- Scratch roles (`RegisterMap`): `Scratch0..Scratch4` -> `r22..r26`, `AddrScratch` -> `r27` by default; `ReturnReg` is fixed `r0` and `Arg(i)` is fixed `r0..r3`. Home registers are `r0..r21`; parameters 0..3 prefer their incoming `r0..r3`. Inline asm operands lock/mention registers; if a default scratch register is locked, `RegisterMap.Create` remaps the affected scratch role to a free home register (trying `r21..r4`, then `r3..r0`) and adds the replacement to the RA-reserved set; if there are not enough free registers it reports `CodeGen_NotEnoughRegisters` through `ErrorReporter.Throw`.
- **Leaf function** = no direct calls, no indirect calls and no inline asm. It saves/restores nothing in the prologue/epilogue; its `UsedRegisters` is its clobber set. Around a call to a leaf function the caller pushes/pops only the intersection of its own `UsedRegisters` with the callee's clobber set, and only for `r4..r21` (`EmitCallerSaves` skips `r0..r3`; restoring `r0` would destroy the return value).
- **Non-leaf function** is callee-saved for its caller: it saves in its prologue and restores in its epilogue its transitive clobber set (`UsedRegisters` + directly called leaf functions' used registers + the indirect-call union + all home registers `r4..r21` if it contains inline asm), except `r0..r3` which are caller-saved ABI registers and are never pushed/popped. Therefore a direct caller saves nothing around a call to a non-leaf function.
- **Call-aware coloring (Stage 3)**: non-leaf functions may still place variables in `r0..r3` when their live range does not overlap a call instruction - `CollectCallClobberedVariables` forbids `r0..r3` only for call-clobbered variables. Functions with inline asm reserve `r0..r3` for RA entirely (`FunctionContext.Create`). Calls never save/restore `r0..r3` around `CALL`.
- **Indirect calls** may reach any leaf function or `main`: the caller saves its intersection with `IndirectClobbers` = union of leaf clobber sets + `main` clobbers. `main` saves nothing and ends with `END`, but participates in this analysis as a clobbering function. External (`extern`/Nanasm) functions are not analyzed and are treated as preserving home registers.
- **Parameter marshalling**: parameters 0..3 arrive in `r0..r3`; a parameter whose home is `r0..r3` uses a parallel-move scheduler (cycles are broken through `Scratch0`), a home above `r3` gets a direct `MOV`, a stack home gets `ADDR_SCRATCH = offset; ADDR_SCRATCH += rSP; STORE_IND incoming`. Parameters 4+ come through pseudo-globals `__param_<func>_<name>` and are loaded after the ABI moves (because their home may also be `r0..r3`); `EmitStackParam` requires a register home and emits `LOAD` + cast for non-pointers.
- **Effect**: `int sum(int a, int b) { return a + b; }` now compiles to 3 instructions - `ADD r0, r1; CASTS.S32 r0; RET` (covered by `tests/Nantuc.VmApplication.Tests/Compiler/AbiTests.cs`).

**`VariableAccessAnalyzer`** (`Nantuc.Compiler.C.CodeGenerator.RegistersAlloc`) - `CollectAddressTakenVars`: names `x` to which `&x` is applied (address-taken variables are excluded from coloring); the walk also visits the target expression of `goto *expr`. Def/use positions are now computed by `CfgBuilder` per basic block.

**`ExpressionGenerator`** - `partial class` of 14 files (namespace `Nantuc.Compiler.C.CodeGenerator.Expression`, folder `Expression/`). Public API is `GenerateExpression(expr, targetReg)`; `GenerateExpression(expr)` is a compatibility wrapper over `RegisterMap.Default.Scratch0` (default `r0`), and internal call sites pass `Regs.Scratch0` or another mapped role explicitly. Internally distributed across partials:
- `ExpressionGenerator.cs` - root + `GenerateExpression(expr)` / `GenerateExpression(expr, targetReg)`; `LabelAddressNode` -> `LDI targetReg, label_asm_name`.
- `ExpressionGenerator.Assignment.cs` - `GenerateAssignmentExpr(assign, targetReg)` - **assignment-as-expression** (result = new value). Covers:
  - `arr[i] = value` (via `StoreR0ToArrayElement`)
  - `*ptr = value` (via `GenerateExpression(operand, r0)` + `STORE_IND`)
  - `obj.field = value` (via `GenerateMemberAddress(member, r0)` + `STORE_IND`)
  - `x = value` (via `StoreFromRegister`)
  - compound: `arr[i] op= value`, `*p op= value`, `obj.f op= value`, `x op= value` - via `GenerateCompoundAssignmentExpr` -> `GenerateCompoundIndirectExpr` / `GenerateCompoundIdentExpr`.
  - **`CheckConstTarget` (internal) at the beginning** - a single point for checking `const`.
  - **`EmitCastToType` after each write** - overflow for narrow types.
- `ExpressionGenerator.Binary.cs` - `GenerateBinaryOp`:
  - Comparisons - `Cmp` + jumps -> `1`/`0`.
  - `&&`/`||` - `GenerateLogicalAndOr`; the left operand is computed in `targetReg` unless it would alias the right operand, in which case `Regs.Scratch0` is used; the result is in `targetReg`.
  - Constant folding: `NumberNode op NumberNode`.
  - Optimization `targetReg == left operand`: right into `Regs.Scratch1`/`Regs.Scratch2` (default `r23`/`r24`; a simple identifier may reuse its home register when pointer scaling does not mutate it), `ApplyPointerArithmeticScaling` for `+`/`-` with pointers.
  - Pointer arithmetic: `ptr ± int` - scaling `int` by `sizeof(*ptr)`; `int + ptr` - the same. `ptr - ptr` is not scaled.
- `ExpressionGenerator.PointerOps.cs` - `GenerateAddressOf` + `GenerateDereference` + the pointed-type resolver.
  - `&&label` (`LabelAddressNode`) has type `"void*"`: it can be assigned to pointers, stored in arrays/dispatch tables, passed to calls, and compared as an unsigned address.
  - **Pointers of any depth:** `*p`, `**p`, `***p`. A type is a C-notation string (`"int"`, `"int*"`, `"int**"`), the level is the number of trailing `*`. `ResolvePointedType(expr)` = `TryResolveExprType(expr)` -> peel one `*` -> `GetSizeForType`.
  - `int **p` -> `PointedType = "int*"`: `*p` is an 8-byte load, `**p` is a 4-byte load. `sizeof(*pp) == 8`, `sizeof(**pp) == 4`; `sizeof(*sp)` for `struct S *sp` is `StructLayout.Size`.
  - `CodeGenUtils.GetSizeForType` maps any `T*...` to `S64`, so deref/assignment/compound/indexing/increment/pointer arithmetic/`sizeof` need no per-level code.
  - `&` works on variables, `*expr` (`&*e == e`), array elements and struct fields.
  - `TryResolveExprType` is a **best-effort semantic** type: literals -> `"int"`, `!` -> `"int"`, `sizeof` -> `"ulong"`, `p + i` -> the type of `p`. The name is consumed for (a) pointer-ness, (b) `sizeof` fallback, (c) the `++`/`+=` step - so the exact width of a literal only matters for `sizeof` (where `NumberNode` has its own `4` rule).
- `ExpressionGenerator.Arrays.cs` - `ArrayAccessNode` + `StoreR0ToArrayElement`.
- `ExpressionGenerator.Calls.cs` - `FunctionCallNode`/`IndirectCallNode` + call-site casts of arguments to the parameter type (skipped when `IsCanonicalValue` says the value is already canonical). Arguments 0..3 go to `RegisterMap.Arg(i)` (`r0..r3`), arguments 4+ of a direct call go through pseudo-globals via `Regs.Scratch0`; indirect callee uses `Regs.Scratch4`; caller-save pushes/pops only `r4..r21` from `UsedRegisters` intersected with `FunctionAbiTable` clobbers (`EmitCallerSaves`/`EmitCallerRestores`), never `r0..r3`; result is moved from `ReturnReg` only when `targetReg != r0`.
- `ExpressionGenerator.Cast.cs` - `GenerateCast`; pointer casts are no-ops (`S64`), `(void)` evaluates and discards.
- `ExpressionGenerator.Conditions.cs` - `GenerateCondition` (expansion of `&&`/`||`, comparisons, comparison with zero).
- `ExpressionGenerator.Helpers.cs` - `SaveRegToStack`/`RestoreRegFromStack`; `ExpressionSaveDepth`, slot = `TotalLocalSize + ExpressionSaveDepth * 8`, address via `Regs.AddrScratch` (default `r27`; may be remapped by `RegisterMap`). Also `IsSimpleOperand` (no save slot; includes `LabelAddressNode` as one `LDI`) and `IsCanonicalValue` (skip redundant overflow casts).
- `ExpressionGenerator.Increment.cs` - **`GenerateIncrement`** - `++`/`--` for `Identifier`/`ArrayAccess`/`Dereference`/`MemberAccess`. At the beginning - `const` checks. Step = 1 for scalars, **`sizeof(pointee)` when the lvalue value is itself a pointer** (`(*pp)++`, `pp[i]++`) - via `GetLValueStepBytes`/`GetIndexedElemStepBytes`. After the step and after load - `EmitCastToType`.
- `ExpressionGenerator.MemberAccess.cs` - `GenerateMemberAddress` + `.`/`->`; `(*p).x`, `(*pp)->x` (`DereferenceNode` is resolved through `TryInferStructTypeFromPointerExpr`).
- `ExpressionGenerator.Signedness.cs` - `IsExpressionSigned` (pointer casts are unsigned).
- `ExpressionGenerator.Sizeof.cs` - `SizeofTypeNode`/`SizeofExprNode`; expression type is inferred through the pointer resolver (`&`, casts, calls, `p + i`), struct pointee - `StructLayout.Size`.
- `ExpressionGenerator.Unary.cs` - `GenerateUnaryOp` (for `-`, `!`, `~`).

**`StatementGenerator`** - `partial class` of 6 files + `StatementTypeResolver` (namespace `Nantuc.Compiler.C.CodeGenerator.Statement`, folder `Statement/`). Public API - `GenerateBlock(BlockNode block, bool isFunctionBody = false)`; internally distributed across partials:
- `StatementGenerator.cs` - root + switch over nodes, `_loopStack`; `LabelNode` -> `MarkLabel`, `GotoNode` -> `EmitJmp`, `ComputedGotoNode` -> evaluate target into `Scratch0` + `JMP_IND`.
- `StatementGenerator.Assignments.cs` - `GenerateAssignment` (4 lvalue branches) + register fast paths (`TryGenerateRegisterFastPath`, `TryGenerateRegisterBinaryFastPath`, `TryGenerateDeadLeftBinaryFastPath` using `Allocation.DeadAfterUse`); **at the beginning calls `_exprGen.CheckConstTarget`**.
- `StatementGenerator.CompoundAssignments.cs` - `GenerateCompoundAssignment` -> `GenerateCompoundArrayElement` / `GenerateCompoundDeref` / `GenerateCompoundMember` / `GenerateCompoundIdent`; **overflow casts on all lvalues**; `+=`/`-=` scale the rvalue by `sizeof(pointee)` when the lvalue value is a pointer (`*pp += 1`, `pp[i] += 1`).
- `StatementGenerator.ControlFlow.cs` - `GenerateIf`/`GenerateWhile`/`GenerateFor`/`GenerateDoWhile`/`GenerateReturn` (with `EmitCastToType` to the return type)/`GenerateBreak`/`GenerateContinue`.
- `StatementGenerator.Declarations.cs` - local declarations + initialization.
- `StatementGenerator.InlineAsm.cs` - validates operand bridges, emits input bridges (`LoadToRegister`/`LDI`) in operand order, calls `new AssemblerParser().Assemble(code, _asm, allowDataSection: false)`, then emits output bridges via `StoreFromRegister` in reverse operand order (see [Inline asm operands](#inline-asm-operands)).
- `StatementTypeResolver.cs` - `IsArrayElemSigned`/`IsPointedSigned`/`IsFieldSigned` (extracted from `StatementGenerator` for readability).

### DirectAssembler

**`AssemblerBase`** (`Nantuc.Compiler.Asm.Base`) - emitter abstraction. Public properties:
- `BaseAddress` - address for jump patching.
- `ErrorReporter` - public property.
- `CodeSectionSize` / `DataSectionStart` / `DataSectionSize` - `{ get; protected set; }`, filled in `Build()`.

**`DirectAssembler`** (`Nantuc.Compiler.Asm`) - direct write to `MemoryStream`:
- `EmitInstruction(uint)` - 4 bytes.
- `EmitInstruction64(uint, ulong)` - 4 + `Align8()` + 8.
- `EmitInstruction64WithLabel(uint, string)` / `EmitJump(uint, string)` - 4 + `Align8()` + placeholder, patched in `Build()`.
- `EmitJumpToAbsolute(uint, ulong)` - 4 + `Align8()` + 8, without patching.
- `EmitData(label, data, relocations)` (+ 2-arg `EmitData(string, byte[])` convenience) - `Align8()`, set `DataSectionStart` on first non-empty data, `MarkLabel`, write; relocation offsets are added to `_patches` and resolved in `Build()`.
- `Build()` - fixes `DataSectionStart`/`DataSectionSize`/`CodeSectionSize`, patches `_patches`.
- `Align8()` - `stackalloc byte[pad]` (0..7 bytes).

**`AssemblerParser`** (`Nantuc.Compiler.Asm.Parser`) - `partial class` of 5 files (`AssemblerParser.cs` + `.Lexing.cs` + `.Instructions.cs` + `.DataSection.cs` + `.Numbers.cs`). Text assembler. **Full instruction set:**
- Without operands: `NOP`, `END`, `RET`, `HALT`, `WAKE`.
- R-format (2 registers): `MOV`, `MOD`, `ADD`, `SUB`, `AND`, `OR`, `XOR`, `IN`, `OUT`, `SHR`, `SHL`, `DIV`, `MULT_INT`, `CMP`, `TEST`.
- U-format (1 register): `JMP_IND`, `CALL_IND`, `WAKE_INT`, `INC`, `DEC`, `NOT`, `PUSH`, `POP`.
- **I+size-format (1 register + `DataSize`): `CASTZ[.S8|.S16|.S32|.S64]`, `CASTS[...]`** - new `FormatIWithSize`, emits `EmitInstI`.
- `LDI reg, const|label` - constant (`0x...` hex) or label.
- `LOAD[.size] reg, addr` / `LOAD_UNSAFE ...`, `STORE[.size] reg, addr` / `STORE_UNSAFE ...`.
- `LOAD_IND[.size] regDst, regAddr` / `STORE_IND[.size] regSrc, regAddr` (+unsafe).
- `JMP`/`JZ`/`JNZ`/`JG`/`JL`/`JB`/`JA`/`CALL` - label or absolute address.

**Split across partials:**
- `AssemblerParser.cs` - fields (`_asm`, `_allowDataSection`, `_pendingData`, `_inDataSection`, `_pendingLabel`, `_currentLine`), `Assemble(...)` (3 overloads), `Build(...)`, `PendingData` record (`Label`, `Data`, `Relocations`), `[GeneratedRegex]` method `GetRexExtensionAsm()`. Mnemonic/register lookup goes through `NanasmLanguageDefinition` maps.
- `AssemblerParser.Lexing.cs` - `ProcessLines`, `SplitStatements` (quotes and comments aware), `ProcessSectionDirective`, `ProcessDataLine`, `ProcessCodeLine`, `GetSectionDirective`, `NormalizeSizeExtension`, `FlushPendingData`.
- `AssemblerParser.Instructions.cs` - `ParseInstruction`, `SplitMnemonicAndSize`, `DispatchInstruction`, `FormatR`/`FormatU`/`FormatIWithSize`/`FormatLDI`/`FormatJumpType`/`FormatLOAD_STORE`/`FormatLOAD_IND_STORE_IND`, `RequireOperands`.
- `AssemblerParser.DataSection.cs` - `TryProcessDataDirective`, `TryAddIntegerData`, `TryAddStringData`, `AddPendingData`.
- `AssemblerParser.Numbers.cs` - `ParseReg`, `TryParseSize`, `TryParseLong`, `TryParseNumber`, `IsNumber`, `ParseNumber`, `TryParseNumberOperand`.

**Size normalization:** `NormalizeSizeExtension` fixes `LOAD . S8` -> `LOAD.S8` via `GetRexExtensionAsm().Replace(instruction, "$1.$2")` (AOT-safe, `[GeneratedRegex]` on `(\w)\s*\.\s*(\w)`). There is a fast-path: if there is no `' . '` or a space around `.` - returns the string without allocations.

**Parser state - instance-level:** `_asm`, `_allowDataSection`, `_pendingData`, `_inDataSection`, `_pendingLabel`, `_currentLine` are mutated in `Assemble`. **Not thread-safe**. `_pendingData` accumulates `PendingData` and is flushed via `FlushPendingData()` at the end of `Assemble`.

**`NanasmLanguageDefinition`** (`Nantuc.Compiler.Asm`) - `MnemonicMap` (`FrozenDictionary<string, OpCode>`), `RegisterMap` (`FrozenDictionary<string, RegType>`), `OpCodeSizeMap` (`FrozenDictionary<string, OpCodeSize>`), `SectionDirectives`/`DataDirectives` (`FrozenSet`), derived `Mnemonics`/`Registers`/`OpCodeSizes`/`Directives` and `MnemonicRegex`/`RegisterRegex`/`OpCodeSizeRegex`/`DirectiveRegex` (no `Compiled`). Uses `WordRegexBuilder`.

**`IRAssembler`** (`Nantuc.Compiler.Asm.IR.Emitеer`) - `partial class` of 3 files (`IRAssembler.cs` + `.Layout.cs` + `.Emit.cs`), list of `AsmItem`:
- `IRAssembler.cs`:
  - `EmitInstruction64(uint, ulong)` validates `HasNeed64IntData(op)`.
  - `EmitInstruction64WithLabel(uint, string)` validates `HasNeed64IntData(op)` (like `DirectAssembler`).
  - `EmitJump(uint, string)` -> `AsmInstruction` with `TargetLabel`.
  - `EmitJumpToAbsolute(uint, ulong)` -> `AsmInstruction(..., isAbsolute: true)`.
  - `EmitData(label, data, relocations)` -> padding-`AsmData(alignment: 8)` + `MarkLabel` + `AsmData(data, alignment: 1, relocations)`. Empty `AsmData` with `alignment: 8` - separator/alignment; relocations are resolved against `labelAddresses` in `EmitDataItem` (an undefined label throws `Asm_UndefinedLabel`).
  - `MarkLabel` - duplicates via `HashSet<string>`; on collision - `Asm_DuplicateLabel` with the position of the existing label (searched linearly).
  - `Build()` - two-pass: `labelAddresses = ComputeLabelAddresses()`, then `EmitItem` for each element; padding is emitted by `PadTo`.
  - `GetItems()` - **public** `List<AsmItem>`, mutations are visible to `Build()`.
- `IRAssembler.Layout.cs` - **pass 1**: `ComputeLabelAddresses()` - `labels`, `DataSectionStart`, `DataSectionSize`, `CodeSectionSize`. `AdvanceInstructionOffset(instr, offset)` - unified offset logic for instructions; `Align(offset, alignment)` - extension on `ulong`.
- `IRAssembler.Emit.cs` - **pass 2**: `EmitItem`, `EmitInstructionItem` (4 bytes of code, `PadTo(8)`, 8 bytes of data for `HasImmediate`/`IsJump`), `EmitDataItem` (`PadTo(alignment)`, bytes, applies `DataRelocation`s to a clone of data), `PadTo` (uses `stackalloc byte[PaddingChunkSize]`, `PaddingChunkSize = 64`, writing in chunks), `ResolveJumpTarget` (`Asm_UndefinedLabel` if no label).

> **Important:** `ComputeLabelAddresses` (Layout) and `EmitItem` (Emit) must compute `offset` **identically**. Both implementations rely on the common `Align(...)` (`offset.AlignUp(alignment)`).

**`InstructionEncoder`** (`Nantuc.Compiler.Asm.Utils`) - encoding of a 32-bit word:
- `Encode`/`EncodeR`/`EncodeI`/`EncodeU`/`EncodeJ` - formats.
- Specialized: `EncodeLDI`/`EncodeLOAD`/`EncodeSTORE`/`EncodeLOAD_IND`/`EncodeSTORE_IND`/`EncodeCALL`/`EncodeRET`/`EncodeHALT`/`EncodeWAKE`/`EncodeEND`/`EncodeNOP`.
- **`Decode(uint)`** - covers all opcodes, including `LOAD_UNSAFE`/`STORE_UNSAFE`/`LOAD_IND_UNSAFE`/`STORE_IND_UNSAFE`/`CMP`/`TEST`/`WAKE_INT`/`CASTZ`/`CASTS` (`CASTZ.S8 r0`, `CASTS.S32 r1`).
- Extension blocks: `OpCode.ToUint()`/`AsText`, `RegType.ToUint()`/`AsText`, `OpCodeSize.ToUint()`/`AsText`.
- Extension block on `BinaryWriter`: `WriteInstruction(uint)`, `Align8()`, `WriteInstructionWithData64(uint, ulong)`. **Not used in `DirectAssembler`** (has its own methods), but available for custom backends.

**`AsmExtensions`** (`Nantuc.Compiler.Asm.Utils`) - extension block on `AssemblerBase`. The code generator works only through these methods:
- R-format: `EmitMov`, `EmitMult`, `EmitAdd`, `EmitSub`, `EmitMultInt`, `EmitDiv`, `EmitAnd`, `EmitOr`, `EmitXOr`, `EmitShl`, `EmitShr`, `EmitMod`, `EmitCmp`.
- U-format: `EmitPush`, `EmitPop`, `EmitNot`, `EmitInc`, `EmitDec`.
- Special: `EmitLdi(ulong)`, `EmitLdi(string)`, `EmitLoadInd`, `EmitStoreInd`, `EmitLoad`, `EmitStore` (2 overloads).
- Jumps: `EmitJmp`, `EmitJz`, `EmitJnz`, `EmitJl`, `EmitJg`, `EmitJb`, `EmitJa`, `EmitCall`; `EmitInstJAbsolute`.
- Without operands: `EmitEnd`, `EmitRet`, `EmitNop`, `EmitHalt`, `EmitWake`.
- General: `EmitInst`, `EmitInstU`, `EmitInstR`, **`EmitInstI`** (used for `CASTZ`/`CASTS`), `EmitInstJ`, `EmitInstJAbsolute`, `EmitInstWithData`, `EmitInstWithLabel`.

**`CodeGenUtils.EmitCastToType(reg, size, isSigned)`** (`Nantuc.Compiler.C.CodeGenerator`) - extension on `AssemblerBase`:
- `size == S64` -> no-op;
- `isSigned == true` -> `EmitInstI(OpCode.CASTS, reg, size)`;
- `isSigned == false` -> `EmitInstI(OpCode.CASTZ, reg, size)`.

**`CodeGenUtils.EmitMultiplyByConstant(reg, multiplier, scratch)`** - extension on `AssemblerBase`; `multiplier <= 1` no-op, `2` is `ADD reg, reg`, powers of two are repeated `ADD`, otherwise `LDI scratch, multiplier; MULT_INT reg, scratch`.

### Optimizations

**`AstOptimizer`** (`Nantuc.Compiler.C.Optimizations`) - `Add`/`Insert`/`Remove`/`RemoveAt`, `Count`, `GetType(i)`. `Optimize(program)` returns `IEnumerable<IReadOnlyLogOptimization>` - one per rule. There are no rules in this batch.

**`IROptimizer`** (`Nantuc.Compiler.Asm.IR`) - `Optimize(items, maxPasses = 5)` - up to a fixed point. Skips `AsmLabel`, applies the first matching rule. `Clear()` on all rules at the beginning.

## API examples

**Full pipeline:**

```csharp
using Nantuc.Compiler.C.Lexer;
using Nantuc.Compiler.C.Parser;
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.FunctionGen;
using Nantuc.Compiler.C.Optimizations;
using Nantuc.Compiler.Asm.IR;
using Nantuc.Common;
using Nantuc.Diagnostics;

var ErrorReporter = new ErrorReporter();
string source = """
    const int LIMIT = 10;
    int main() {
        int x = 42;
        if (x < LIMIT) {
            return x;
        }
        return LIMIT;
    }
    """;

var tokens = new Lexer(source, ErrorReporter, "main.nc").Tokenize();
var program = new Parser(tokens, ErrorReporter, "main.nc").Parse();
new AstOptimizer().Optimize(program);

var structTable = StructLayout.Resolve(program.StructNodes, ErrorReporter);
var asm = new IRAssembler(baseAddress: 0x1000, ErrorReporter);
new FunctionGenerator(asm, structTable, ErrorReporter).Generate(program);

var items = asm.GetItems();
new IROptimizer().Optimize(items);

byte[] bytecode = asm.Build();
Console.WriteLine($"code: {asm.CodeSectionSize}, data: {asm.DataSectionSize} @ {asm.DataSectionStart}");
```

**Overflow of narrow types:**

```c
int main() { byte b = 250; b += 10; return b; }            // 4
int main() { byte b = 0; b--; return b; }                 // 255
int main() { char c = 32767; c += 1; return c; }          // -32768 (char = S16)
int main() { short s = 30000; s += 10000; return s; }     // -25536
int main() { ushort u = 65535; u += 1; return u; }        // 0
int main() { int i = 0x7FFFFFFF; i += 1; return i; }      // INT_MIN
byte f() { return 300; }                                  // 44
int g(byte x) { return x; } g(300);                       // x = 44
byte a[2]; a[0] = 250; a[0] += 10;                        // a[0] == 4
```

**Assignment-as-expression:**

```c
int main() { int x = 10; return (x >>= 1) * 3; }          // 15 (x = 5)
int main() { int x; return (x = 5) + 1; }                 // 6
int main() { int x; y = (x = 3) + 1; return x + y; }      // 7
int main() { int a[3]; int x = (a[1] = 25) + 5; ... }     // writes to a[1], not a[0]
```

**Pointers of any depth:**

```c
int main() { int a[1] = { 77 }; int *p = a; int **pp = &p; return **pp; }      // 77
int main() { int a[1] = { 0 }; int *p = a; int **pp = &p; **pp = 42; return a[0]; }  // 42
int main() { int *v[2]; int **pp = v; return sizeof(*pp); }                     // 8
int main() { int *v[2]; int **pp = v; return sizeof(**pp); }                    // 4
int main() { int a[3] = {1,2,3}; int *p = a; int **pp = &p; (*pp)++; return **pp; }  // 2 - step is sizeof(**pp) = 4
void set(int **pp) { **pp = 42; }                                               // out-parameter
void swap(int **a, int **b) { int *t = *a; *a = *b; *b = t; }
```

`++`/`--`/`+=`/`-=` on a pointer-valued lvalue (`*pp`, `pp[i]`, array elements of pointer type) step by `sizeof(pointee)`, not by 1 byte.

`struct S **pps; (*pps)->x = 1;` also works (`*` on any pointer level in member access). `struct` fields of pointer type are supported (`struct node { int value; struct node *next; };`): a pointer field has size/alignment 8, self/mutual pointers resolve in one pass, and chains such as `p->next->value` work. `const` qualifiers on fields are represented by `StructField`/`FieldInfo`.

**`const`:**

```c
const int LIMIT = 100;
int * const p = &a;              // p cannot be reassigned, *p can
const int *q = &a;               // q can, *q cannot
const int arr[3] = { 1, 2, 3 };  // arr[i] cannot

x = 6;              // - CodeGen_AssignmentToConst (1316)
x++;                // - CodeGen_IncrementOfConst  (1317)
(x = 6) + 1;        // - also - via GenerateAssignmentExpr
arr[0] = 10;        // -
*p = 10;            // - (if p = const int*)
p = &b;             // - (if p = int* const)
```

**Direct assembler + Nanasm:**

```csharp
var parser = new AssemblerParser();
byte[] bytecode = parser.Assemble("""
    .data
    msg:   .asciz "Hello, Nanasm!\n"
    n:     .quad 0
    .text
    _start:
        LDI r0, msg
        LOAD.S8 r1, msg
        CASTS.S32 r1            ; sign extension
        END
    """, baseAddress: 0x1000, ErrorReporter);
```

**Disassembly:**

```csharp
InstructionEncoder.Decode(raw);   // "ADD r1, r2" / "CASTS.S32 r0" / "UNKNOWN" is gone
```

## Module proximity to the user

Medium. The Nantuc C user works through `VmApplication.Compile(source)`; the language/extension author - here.

- Author of new syntax - `Lexer`/`Parser` (partials in `Parser/*.cs`)/`ASTNode` (`C/AST/`).
- Author of optimizations - `IAstOptimizationRule`/`IOptimizerIRRule`.
- Author of a new backend - `AssemblerBase`.
- Author of a new ISA target - `InstructionEncoder` + `AsmExtensions`.
- Author of Nanasm scripts - `AssemblerParser` with sections `.data`/`.bss`/`.text`/`.code` (partials in `Asm/Parser/`).

**Things worth doing:**
- `IRAssembler` for the production pipeline; `DirectAssembler` - for tests.
- User optimizations - via `Add` in `AstOptimizer`/`IROptimizer`; rules are idempotent (`Clear()` on entry).
- For inline-asm - `NanasmLanguageDefinition.MnemonicMap`/`RegisterMap` as the source of truth.
- **`const`** - use as a guarantee of immutability in APIs and internal data.
- **Overflow** - write into narrow types (byte/char/short/int/uint/ushort) as in regular C; casts are inserted by the code generator.
- `InstructionEncoder.Decode(uint)` - for debugging.
- **Adding a new expression** - a new partial `ExpressionGenerator.Xxx.cs` in `CodeGenerator/Expression/`; **a new operator** - a new partial `StatementGenerator.Xxx.cs` in `CodeGenerator/Statement/`. API methods do not change, `Parser`/`StatementGenerator.cs` only dispatches.
- **Adding a new data directive** - in `AssemblerParser.DataSection.cs` (one case in `TryProcessDataDirective`); **a new operand format** - in `AssemblerParser.Instructions.cs` (`Format*` + case in `DispatchInstruction`).

**Things not worth doing:**
- Relying on `FunctionNode.Body` for `extern` - it is `null!` there.
- Relying on `RegisterAllocator` for >22 simultaneously live scalars (default home pool is `r0..r21`; inline asm locks/remapped scratch replacements reduce it further).
- `.data` in inline-asm - forbidden.
- One `AssemblerParser` across multiple threads - not thread-safe.
- **Relying on compile-time folding of `const`** - it does not exist; `const int N = 10; int arr[N];` - a parsing error.

## Special information

### Labels, `goto`, and computed goto

Nantuc C supports:

- `name:` - a named label;
- `goto name;` - a direct jump;
- `&&name` - a label address as a `void*` value (GNU C *labels as values*);
- `goto *expr;` - a computed jump to the address produced by `expr`.

Dispatch-table example:

```c
int main() {
    int acc = 1;
    int state = 0;
    void *table[3];
    table[0] = &&load;
    table[1] = &&twice;
    table[2] = &&done;

dispatch:
    goto *table[state];

load:
    acc = acc + 2;
    state = 1;
    goto dispatch;

twice:
    acc = acc * 2;
    state = 2;
    goto dispatch;

done:
    return acc;   // 6
}
```

**Rules and scope.**

1. A label belongs to a function, not to a block. Nested `{}` do not create a new label scope: all labels of a function share one namespace. A duplicate in the same function is `CodeGen_DuplicateLabel`; the same name in different functions is allowed.
2. Label names are separate from variables and functions (as in C). For example, `int x; goto x; x: return x;` is valid: `goto` and `x:` use the label, `return x` uses the variable.
3. `goto name` and `&&name` must reference a label in the **same** function; otherwise the compiler reports `CodeGen_UndefinedLabel`. Jumping into or out of a nested block is allowed, as in C. `break`/`continue` still target only the lexically enclosing loop.
4. `goto *expr` has no static target check. In a valid program `expr` is the address of a label in the same function obtained via `&&label` (it may be copied through pointers, arrays, and passed to calls). Jumping to a label of another function, to an address after that function returned, to an arbitrary integer, or to `0` is undefined behavior. The VM checks only that the address is below RAM size; there is no active-call or label-membership check.
5. A label address is a code address, not a safe reference to a function frame. After `RET` the numeric address remains, but `rSP`, local offsets, saved registers, and the return address belong to another call. Therefore **there are no global labels**: jumping into the body of a function that has already returned cannot restore its frame and will almost certainly corrupt the stack/registers. For cross-function state, use an explicit `state` + `switch`/`while`, tail calls, or a separate continuation mechanism rather than `goto`.

**How the compiler implements it.**

- `Parser.Statements.cs` parses `label:`, `goto name;`, and `goto *expr;`; `Parser.Expressions.cs` recognizes `&&label` as `LabelAddressNode` in `ParseUnary`. Binary `&&` remains logical AND.
- AST: `LabelNode(Name)`, `GotoNode(Target)`, `ComputedGotoNode(Target)`, `LabelAddressNode(Label)`.
- `FunctionLabelCollector` walks the function, checks duplicates and unresolved references, and assigns every label a unique assembly name (`L<n>`). Equal user label names in different functions therefore never merge into one code-section symbol.
- Code generation: `label:` -> `MarkLabel(L<n>)`; `goto name` -> `JMP L<n>`; `&&name` -> `LDI reg, L<n>`; `goto *expr` -> evaluate `expr` into a scratch register + `JMP_IND reg`.
- `CfgBuilder` adds an edge from the `goto` block to the label block, and for a computed goto an edge to every label in the function whose address is taken via `&&`. Liveness and register coloring therefore account for jumps around structured constructs, including irreducible graphs.
- Analysis limitation: a `goto *expr` target is modeled as the set of labels whose address is taken in that function. Deriving another label address by arithmetic on `&&label`, or passing addresses between functions, is outside this model; use `asm` for such low-level tricks.

**Implementation options compared.**

| Option | Pros | Cons / when to use |
|---|---|---|
| **C/GNU style: function-scoped labels + `goto`/`goto *expr`** (implemented) | Familiar C semantics, supports leaving deeply nested loops, GNU-compatible syntax for jump tables; minimal frontend changes | A label is visible to the whole function rather than only its block; no static protection against `goto *` through a foreign/stale address. Good default for a C-like language |
| **Block-scoped labels** (a label is visible only in its block and nested blocks; entering/leaving is restricted) | Easier static structure checks, less spaghetti, easier optimization | Not C-compatible: cannot leave a nested loop with one `goto`; more complex name lookup and diagnostics; computed goto still needs active-frame checks |
| **Explicit label values / opaque handles** (`label_t`, separate type, possibly function id + activation generation; VM validates handles) | Safer: addresses cannot be forged, jumps after return can be rejected; useful for sandbox/VM | Requires new VM types/operations, runtime checks, ABI and possibly calling-convention changes; heavier and slower than code addresses. Makes sense as a separate safe mechanism, not as ordinary C-compatible `goto` |
| **Global labels / continuations** (global label table, cross-function jumps) | Could support hand-written coroutines/state machines | Unsafe as plain `goto`: requires saving/restoring frames, or real continuations/activation records. Otherwise jumping into a foreign/finished function breaks `rSP`, locals, and return. Not recommended as a C `goto` extension |

Recommendation for Nantuc C: keep **C/GNU style with function scope** as the primary option. Do not add global labels; if safe cross-function transfer is needed later, design it separately as a continuation/handle with activation validation rather than extending `goto`.

### AST node catalog

All nodes are in **`Nantuc.Compiler.C.AST`**, files in `C/AST/` (34 node classes; `InlineAsmOperand` and `StructField` are helper types in the same folder/file). The base `ASTNode` - only `NameNode`. `Parser.Parse()` returns `ProgramNode`.

**Roots / declarations**

| Node | What it contains | Where it is created |
|---|---|---|
| `ProgramNode` | `GlobalVarNodes`, `FunctionNodes`, `StructNodes`, `IncludesList` | `Parser.TopLevel.cs` -> `Parse()` |
| `StructDeclNode` | `Name`, `Fields: List<StructField>` (`StructField`: `Type`, `Name`, `PointerLevel`, `IsConst`, `IsPointedConst`, `PointedType`, `IsPointer`, `ValueType`) | `Parser.TopLevel.cs`, `struct Name { ... }` branch |
| `FunctionNode` | `Name`, `ReturnType`, `Parameters`, `Body`, `IsExternal`, `LocalSize`, **`ReturnIsPointer`** | `Parser.Declarations.cs` -> `ParseFunction`, `Parser.TopLevel.cs` -> `extern` branch |
| `ParameterNode` | `Type`, `Name`, `IsPointer`, `PointedType`, `IsConst`, `IsPointedConst` | `Parser.Declarations.cs` -> `ParseFunction` |
| `VariableNode` | `Type`, `Name`, `Initializer`, `ArrayInitializer`, `IsArray`, `ArraySize`, `IsPointer`, `PointedType`, `StructTypeName`, `IsConst`, `IsPointedConst` | `Parser.Declarations.cs` -> `ParseVariableTail` |

**Statements**

| Node | What it contains | Where it is created |
|---|---|---|
| `BlockNode` | `Statements` | `Parser.Statements.cs` -> `ParseBlock`, `ParseBody` |
| `IfNode` | `Condition`, `ThenBlock`, `ElseBlock?` | `Parser.Statements.cs` -> `ParseIf` |
| `WhileNode` | `Condition`, `Body` | `Parser.Statements.cs` -> `ParseWhile` |
| `DoWhileNode` | `Body`, `Condition` | `Parser.Statements.cs` -> `ParseDoWhile` |
| `ForNode` | `Init`, `Condition`, `Increment`, `Body` | `Parser.Statements.cs` -> `ParseFor` |
| `ReturnNode` | `Value?` | `Parser.Statements.cs` -> `ParseReturn` |
| `BreakNode` / `ContinueNode` | - | `Parser.Statements.cs` -> `ParseBreak` / `ParseContinue` |
| `LabelNode` | `Name` | `Parser.Statements.cs` -> `ParseLabel` |
| `GotoNode` | `Target` | `Parser.Statements.cs` -> `ParseGoto` (`goto name;`) |
| `ComputedGotoNode` | `Target` | `Parser.Statements.cs` -> `ParseGoto` (`goto *expr;`) |
| `InlineAsmNode` | `AsmCode: string`, `Operands: List<InlineAsmOperand>` | `Parser.Statements.cs` -> `ParseInlineAsm` |
| `InlineAsmOperand` (not an `ASTNode`) | `Register`, `Value`, `OutputVariable`; `IsInput`/`IsOutput`/`IsLock` | `Parser.Statements.cs` -> `ParseInlineAsm` |

**Expressions**

| Node | What it contains | Where it is created |
|---|---|---|
| `NumberNode` | `Value: long` | `Parser.Expressions.cs` -> `ParseNumberAtom` (from `ParsePrimary`) |
| `StringLiteralNode` | `Text: string` (escapes expanded), `Length` | `Parser.Expressions.cs` -> `ParseStringAtom` (from `ParsePrimary`) |
| `CastNode` | `TypeName`, `PointerLevel`, `IsPointer` (`=> PointerLevel > 0`), `Operand` | `Parser.Expressions.cs` -> `ParseCast` |
| `IdentifierNode` | `Name` | `Parser.Expressions.cs` -> `ParseIdentifierAtom` |
| `AssignmentNode` | `Name`, `IndexExpr?`, `LValue`, `CompoundOp?`, `Value` | `Parser.Expressions.cs` -> `ParseAssignment` |
| `BinaryOpNode` | `Operator`, `Left`, `Right` | `Parser.Expressions.cs` -> `ParseLogicalOr`/`And`, `ParseBitwiseOr`/`Xor`/`And`, `ParseEquality`, `ParseRelational`, `ParseShift`, `ParseAdditive`, `ParseMultiplicative`, `ParseComma` |
| `UnaryOpNode` | `Operator`, `Operand` | `Parser.Expressions.cs` -> `ParseUnary` |
| `IncrementNode` | `Target`, `Delta`, `IsPrefix` | `Parser.Expressions.cs` -> `ParseUnary` (prefix), `ParsePrimary` (postfix) |
| `FunctionCallNode` | `Name`, `Arguments` | `Parser.Expressions.cs` -> `ParseIdentifierAtom` |
| `IndirectCallNode` | `Callee`, `Arguments` | `Parser.Expressions.cs` -> `ParsePostfixIndirectCall` |
| `ArrayAccessNode` | `ArrayName`, `Index` | `Parser.Expressions.cs` -> `ParseIdentifierAtom` |
| `AddressOfNode` / `DereferenceNode` | `Operand` | `Parser.Expressions.cs` -> `ParseUnary` |
| `LabelAddressNode` | `Label` (`&&name` -> label address) | `Parser.Expressions.cs` -> `ParseUnary` |
| `MemberAccessNode` | `Object`, `FieldName`, `IsArrow` | `Parser.Expressions.cs` -> `ParsePostfixMemberAndIncrement` |
| `SizeofTypeNode` / `SizeofExprNode` | `TypeName`/`PointerLevel`, `Operand` | `Parser.Expressions.cs` -> `ParseUnary` |

Total 34 successors. **Who walks the AST in the code generator:** `ExpressionGenerator` (all partials), `StatementGenerator` (all partials + `StatementTypeResolver`), `SaveDepthEstimator`, `RegisterAllocator` (`CfgBuilder` - def/use per block incl. inline asm operands and goto/computed-goto edges, `VariableAccessAnalyzer.CollectAddressTakenVars`), `LocalVarCollector.Collect`, `FunctionLabelCollector.Collect`, `ConstantEvaluator`, `FunctionAbiTable.Visit`, `InlineAsmAnalysis.Visit`. When adding a node - update all these places.

### Narrow integer type overflow

The code generator emits `CASTZ`/`CASTS` (opcodes 43/44) after writing to a variable/register/field/array element/return - so that the value in the register is always in the canonical form of its type.

**Canonical forms:**

| Type | `OpCodeSize` | Signed | Range |
|---|---|---|---|
| `byte` | S8 | no | `0..255` (upper 56 bits - zeros) |
| `char` | **S16** | yes | `−32768..32767`, sign-extended |
| `short` | S16 | yes | `−32768..32767` |
| `ushort` | S16 | no | `0..65535` |
| `int` | S32 | yes | `−2³¹..2³¹−1`, sign-extended |
| `uint` | S32 | no | `0..2³²−1` |
| `long` | S64 | yes | as is |
| `ulong` | S64 | no | as is |

> **`char` in Nantuc C is 16-bit signed (`S16`)**, not 8-bit as in standard C. Consequences: `sizeof(char) == 2`; `char c = 120; c += 100;` -> `220` (fits in int16); `char c = 32767; c += 1;` -> `−32768` (wrap).

**Where casts are inserted (`Nantuc.Compiler.C.CodeGenerator`, by partials):**

| Event | Cast | Partial |
|---|---|---|
| `LOAD[.size]` from memory | `LOAD` zero-extends -> **`CASTS.S<size>`** for signed types | `VariableAccessor` |
| `STORE[.size]` to memory | `STORE` truncates itself - no cast needed | `VariableAccessor` |
| `x = value`, `x op= value`, `x++` (register) | after the operation - `CASTZ`/`CASTS` in the home register | `VariableAccessor`, `Assignment.cs`, `Increment.cs`, `CompoundAssignments.cs` |
| `(x = value)`, `(x op= value)`, `x++` in an expression | after the operation - `CASTZ`/`CASTS` in `targetReg` | `Assignment.cs`, `Increment.cs` |
| `arr[i] = value`, `*p = value`, `obj.f = value` | after load and after the operation - `CASTZ`/`CASTS` | `Arrays.cs`, `MemberAccess.cs`, `CompoundAssignments.cs` |
| `arr[i]++`, `(*p)++`, `(obj.f)++` | after load and after `INC`/`DEC` - `CASTZ`/`CASTS` | `Increment.cs` |
| Call-site (argument -> `r0..r3`) | `CASTZ`/`CASTS` to the parameter type unless `IsCanonicalValue` is already true | `Calls.cs` |
| Prologue (parameter 4+ from pseudo-global) | after `LOAD` - `CASTZ`/`CASTS` | `FunctionGenerator` |
| `RETURN` (value in `r0`) | before `JMP epilogue` / `END` - `CASTZ`/`CASTS` to the return type (non-pointer scalar) | `ControlFlow.cs` (`GenerateReturn`) |

**What is NOT cast:**
- Intermediate result of arithmetic - C semantics: `byte + byte` yields `int`; truncation only on the next write.
- `long`/`ulong` - `S64`, `EmitCastToType` no-op.
- Pointers and structs.

**Implementation:**
- `CodeGenUtils.IsSignedType(type)` - `char/short/int/long` -> `true`.
- `CodeGenUtils.EmitCastToType(reg, size, isSigned)` - extension on `AssemblerBase`.
- `VarLocation.IsSigned` / `GlobalInfo.IsSigned` - computed in `VariableLayoutBuilder.Build` / `GlobalMemoryManager.Allocate`.
- `VariableAccessor.LoadToRegister` - `CASTS` after `LOAD`; `StoreFromRegister` - cast of the home register.

### Constness (`const`) - semantics and limitations

`const` in Nantuc C is a **compile-time guarantee of immutability** (not .rodata, not constant folding). The value is stored normally; the write prohibition is diagnosed at the code generation stage.

**Supported forms**

| Declaration | What is forbidden | `VariableNode` fields |
|---|---|---|
| `const int x` | `x = ...; x++; x += ...;` | `IsConst = true` |
| `int * const p` | `p = ...; p++; p += ...;` (`*p = ...` is allowed) | `IsConst = true`, `IsPointedConst = false` |
| `const int *p` | `*p = ...; (*p)++; p[i] = ...` (`p = ...` is allowed) | `IsConst = false`, `IsPointedConst = true` |
| `const int * const p` | both | both `true` |
| `const int arr[N]` | `arr[i] = ...; arr[i]++` | `IsPointedConst = true`, `IsConst = false` |
| `void f(const int x)` | `x = ...` | `ParameterNode.IsConst = true` |
| `void f(const int *p)` | `*p = ...` | `ParameterNode.IsPointedConst = true` |
| `struct S { const int x; }` | `s.x = ...; s.x++` | `StructField.IsConst = true` (copied to `FieldInfo`) |

**Syntax:** `Parser.Declarations.cs` -> `ParseDeclSpec` -> `(type, pointerLevel, prefixConst, ptrConst)`; `[const] type`, `type const`, then any number of `*` (each optionally followed by `const`). `DeclaratorShape(type, level)` builds `IsPointer` / `PointedType` (`int **p` -> `"int*"`). Same star loop in `ParseCast`/`ParseSizeofTypeInParens` via `ParsePointerStars`.

**Checks in the code generator:**
- `ExpressionGenerator.CheckConstTarget(assign)` - **internal, single point** (in `ExpressionGenerator.Assignment.cs`); called from `GenerateAssignmentExpr` (expression-context) and from `StatementGenerator.GenerateAssignment` (`StatementGenerator.Assignments.cs`, statement-context).
  - `assign.IndexExpr != null` -> `IsPointedConst(name)`;
  - `assign.LValue is DereferenceNode` -> `IsPointedConst(ptrName)`;
  - `assign.LValue is MemberAccessNode` -> `var (_, field, _) = ResolveMemberAccessType(member); if (field.IsConst)`
  - simple name -> `IsConst(name)`.
- `ExpressionGenerator.GenerateIncrement` (`ExpressionGenerator.Increment.cs`) - `IsConst`/`IsPointedConst` for `Identifier`/`ArrayAccess`/`Dereference`; `ResolveMemberAccessType(mem).field.IsConst` for `MemberAccessNode`.
- `StatementGenerator.GenerateInlineAsm` (`StatementGenerator.InlineAsm.cs`) - an output bridge to a `const` variable throws `CodeGen_AssignmentToConst`.

**New `ErrorCode`s:**
```csharp
CodeGen_AssignmentToConst = 1316,   // "Cannot assign to const '{0}'"
CodeGen_IncrementOfConst  = 1317,   // "Cannot increment/decrement const '{0}'"
```

**Not supported:**
1. `const` at call-site - `const int*` -> `int*` is not diagnosed.
2. Constant folding - `const int N; int arr[N];` - a parsing error.
3. Multi-level pointer const qualifiers are collapsed to a `(prefixConst, ptrConst)` pair: `int const **` and `int * const *` are not distinguished.
4. `&x` from `const x` yields a regular `int*`.

**With registers:** `RegisterAllocator` does not exclude `const` from candidates - writes are blocked at the code generation level, and the `Store`/`Inc`/`Dec` instruction is never reached. `&x` - `CollectAddressTakenVars` guarantees that such variables live in memory. Inline asm input bridges may read `const`, but an output bridge to `const` is rejected.

### String literals (`"..."`)

A `"..."` in expression position is the **address of a static `char[]` in the data section**, not a list of numeric initializers. A dedicated `StringLiteralNode` exists, so a literal can be passed to a function, returned from it and assigned to a pointer:

```c
int len(char *s) { int i = 0; while (s[i] != 0) i = i + 1; return i; }

int main() {
    print("hi");                 // what used to fail in the parser
    char *p = "hi";              // local pointer
    return len("hello");         // 5
}

char *msg = "hi";                // global pointer
char *greet() { return "hi"; }   // and returned from a function (the address is static - no dangling pointer)
```

**How it works:**

| Step | Where | What it does |
|---|---|---|
| Lexer | `Lexer.Literals.cs` -> `ReadString` | `TokenType.String` with the raw text including quotes |
| Parser | `Parser.Literals.cs` -> `ParseStringText` | expands `\n \t \r \0 \\ \' \" \xNN`, leaves other characters as is; result is a `string` |
| Parser | `Parser.Expressions.cs` -> `ParseStringAtom` | `StringLiteralNode(text)` from `ParsePrimaryAtom` |
| Codegen | `StringLiteralPool.GetLabel` | literal -> `__str_N` label in `.data`; identical literals are interned (one address for all occurrences) |
| Codegen | `ExpressionGenerator` | `StringLiteralNode` -> `LDI reg, "__str_N"` (address), plus rules in `Sizeof.cs`/`Signedness.cs`/`PointerOps.cs` (`char*`) |
| Codegen | `FunctionGenerator.DataSection` | after the function bodies - `EmitData("__str_N", data)` |

Data is emitted lazily: only literals reached by code generation end up in `.data`.

**Data format:** a string element is a `char`, and `char` in Nantuc C is 2 bytes (`S16`, see "Narrow integer type overflow"), so the data is written as **UTF-16LE** + a 16-bit NUL, padded to 8 bytes: `"hi"` -> `68 00 69 00 00 00 00 00`. This is exactly what `print` from `print.nc` expects (`PortCharEncoding.Utf16` port: 2 writes = 1 character). `sizeof("abc") == (3 + 1) * 2 == 8`.

**Limitations and consequences:**

1. **Literals are mutable.** The VM has no read-only segment; `.data` is ordinary RAM, so `char *p = "hi"; p[0] = 'H';` compiles and runs (this is UB in C; here it is just a write to `.data`). `const` in Nantuc C is a compile-time guarantee, not memory protection.
2. **No postfix indexing of arbitrary expressions** - `"hi"[0]` does not parse (the parser only indexes `<identifier>[i]`). Use `char *p = "hi"; p[0]`.
3. **No adjacent literal concatenation** (`"a" "b"`) and no interpolation.
4. **No call-site type checking.** `print("hi")` compiles, but `f("hi")` for an `int` parameter also compiles (the address is truncated to `int`) - there is no semantic analysis at all; types are checked only where code generation cannot proceed without them.
5. The literal address is resolved by the assembler at `Build()` (like `func_*`), so it is correct for any `BaseAddress`.

**Related architectural limitations (not string-specific):** there is no separate semantic pass (parser and code generator are fused, expression types are inferred ad hoc in `TryResolveExprType`/`IsExpressionSigned`); there is no symbol table on the AST level (`GlobalMemoryManager` is created by the code generator); a literal is the only expression kind whose value is a static address, and it requires touching every `ASTNode` switch (when adding a node - update `ExpressionGenerator`, `CfgBuilder`, `VariableAccessAnalyzer`, `LocalVarCollector`, `SaveDepthEstimator`, `ConstantEvaluator`).

### Inline asm operands

The old body-only form is preserved; an optional operand list may be placed between `asm` and the body:

```c
asm (r1 = i, out = r1, r0 = 100, r9) {
    ADD r0, r1;
    MOV r1, r0;
}
asm { NOP; }                  // old syntax: no operands
```

`Parser.Statements.cs` -> `ParseInlineAsm` builds `InlineAsmNode { AsmCode, Operands }`; each operand is an `InlineAsmOperand` (`Register`, `Value`, `OutputVariable`, computed `IsInput`/`IsOutput`/`IsLock`). The operand forms are:

| Form | Meaning | Codegen (`StatementGenerator.InlineAsm.cs`) |
|---|---|---|
| `reg = variable` | input bridge, C -> Nanasm | before the body: `LoadToRegister(variable, reg)`; a local or global variable; arrays and by-value structs are rejected, pointers are allowed; reading a `const` variable is allowed |
| `reg = integer` | constant input bridge | before the body: `EmitLdi(reg, value)`; only an integer literal or unary `+`/`-` of an integer literal (`TryGetInlineAsmConstant`); an expression such as `1 + 2` is rejected with `NotSupported` |
| `variable = reg` | output bridge, Nanasm -> C | after the body: `StoreFromRegister(variable, reg)` (canonicalizes narrow types); the variable must be non-aggregate and writable - a `const` target throws `CodeGen_AssignmentToConst`; the same variable may have only one output bridge |
| `reg` | bare lock | no bridge code; the register is excluded from RA for this function |

- A register may appear once as input and once as output (an inout pair); duplicate in/out roles, a lock combined with a bridge, and duplicate locks are rejected with `NotSupported`. Only general-purpose `r0..r27` are accepted by the operand parser (special registers `rFL`/`rSP`/`rHP`/`rIP` are rejected).
- Input bridges are emitted in operand order before the asm body; output bridges are stored in reverse operand order after the body. All registers mentioned by the operands (bridges and bare locks) are collected by `InlineAsmAnalysis` and passed to RA as extra-reserved. A function containing inline asm is non-leaf, reserves `r0..r3` for RA entirely, and its ABI clobber set includes all home registers `r4..r21`.
- Locking a default scratch register (`r22..r27`) makes `RegisterMap.Create` remap the affected scratch role(s) to free home registers (`r21..r4`, then `r3..r0`) and reserve those replacements; otherwise the default scratch mapping is unchanged.
- The body is still assembled by `new AssemblerParser().Assemble(code, _asm, allowDataSection: false)`, so Nanasm instructions and labels are allowed but `.data`/`.bss` are forbidden. The old `asm { ... }` syntax has empty `Operands` and keeps working.

### WAsm / cross-platform

| Aspect | Status | Comment |
|---|---|---|
| Building to WAsm | - | No `unsafe`, `DllImport`, `LibraryImport`. `stackalloc` only in `DirectAssembler.Align8` (0–7 bytes) and `IRAssembler.Emit.PadTo` (64 bytes). |
| `NativeMemory` | - | Not used. |
| `stackalloc` / `InlineArray` | - | `stackalloc byte[pad]` (0..7 bytes) in `DirectAssembler.Align8`; `stackalloc byte[PaddingChunkSize]` (`PaddingChunkSize = 64`) in `IRAssembler.Emit.PadTo`. |
| `Interlocked` / `Volatile` | - | Not used. |
| `System.Collections.Frozen` | - | `FrozenSet` + **`FrozenDictionary`** (`NanasmLanguageDefinition.MnemonicMap`/`RegisterMap`/`OpCodeSizeMap`). |
| `[GeneratedRegex]` | - | `AssemblerParser.GetRexExtensionAsm()` - the only regex in the hot path. |
| `Regex` without `Compiled` | - | `NanasmLanguageDefinition.MnemonicRegex`/`RegisterRegex`/`OpCodeSizeRegex`/`DirectiveRegex`, `NantucCLanguageDefinition.KeywordRegex`/`ControlFlowRegex`/`TypeAndStorageRegex`, `WordRegexBuilder.Build` - without `Compiled`. |
| `Enum.ToString()` | !!️ | **Removed from diagnostics** - replaced by `TokenTypeExtension.AsText` / `OpCode.AsText`. |
| `DiagnosticData` | - | Ready string at creation, without boxing and reflection. |
| `switch` over `OpCode`/`TokenType` | - | Jump-table, AOT-friendly. |

**Bottom line:** builds under WAsm and AOT if `RegexOptions.Compiled` is removed.

### Compilation pipeline

```
source (Nantuc C)
  │
  ▼
Lexer.Tokenize() -> List<Token>                  // <<=, >>= - 3-character
  │
  ▼
Parser.Parse() -> ProgramNode                     // C.AST; 34 node classes
  │  (ParseDeclSpec: [const] Type [* [* ...]]; ParseFunction: isReturnPointer)
  │  (partials: Parser.cs / .TopLevel.cs / .Declarations.cs /
  │             .Expressions.cs / .Statements.cs / .Literals.cs)
  │
  ├── StructLayout.Resolve(program.StructNodes)
  │
  ▼
FunctionGenerator.Generate(program)               // C.CodeGenerator.FunctionGen
  ├── GlobalMemoryManager.Allocate(...) - IsSigned is computed
  ├── pre-pass: LocalVarCollector + FunctionContext.Create for every non-external func
  ├── FunctionAbiTable.Build(...) -> ctx.Abi (leaf/callees/clobbers)
  ├── MarkLabel("__global_init") + GenerateGlobalInit
  ├── if main exists: EmitJmp("func_main")
  ├── foreach func in FunctionNodes:
  │     ├── prologue: push savedRegs (non-leaf non-main), sub rSP, parameter marshalling
  │     ├── StatementGenerator.GenerateBlock(func.Body, isFunctionBody: true)
  │     │   (partials: StatementGenerator.cs / .Assignments.cs /
  │     │             .CompoundAssignments.cs / .ControlFlow.cs /
  │     │             .Declarations.cs / .InlineAsm.cs)
  │     └── epilogue: add rSP, pop savedRegs (reverse), RET / END for main
  └── EmitDataSection: globals (incl. non-pointer array constants), string literals, pseudo-param slots
  │
  ▼
AssemblerBase (DirectAssembler | IRAssembler)
  │  Assembles at Build():
  │  - IRAssembler: pass 1 (ComputeLabelAddresses) -> pass 2 (EmitItem)
  │  - DirectAssembler:   direct write + _patches patch
  │  - DataSectionStart / DataSectionSize / CodeSectionSize
  │
  ▼
byte[] (32-bit ISA words + 8-aligned data)
```

### Instruction format and `InstructionEncoder`

32-bit ISA word:

```
Bits  0-7   : OpCode         (8 bits, up to 256 opcodes)
Bits  8-12  : Reg1           (5 bits, target/primary register)
Bits 13-17  : Reg2           (5 bits, second source register)
Bits 18-19  : OpCodeSize     (2 bits: 0=S8, 1=S16, 2=S32, 3=S64)
Bits 20-31  : unused
```

**Formats:**

| Format | Method | Examples | Operands |
|---|---|---|---|
| R | `EncodeR(op, regDst, regSrc)` | `MOV`, `ADD`, `SUB`, `AND`, `OR`, `XOR`, `MULT_INT`, `DIV`, `MOD`, `SHL`, `SHR`, `CMP`, `TEST`, `IN`, `OUT` | 2 registers |
| R+size | `Encode(op, regDst, regSrc, size)` | `LOAD_IND`, `STORE_IND` (+unsafe) | 2 registers + size |
| I | `EncodeI(op, reg, size)` | `LDI`, `LOAD`, `STORE` (+unsafe), **`CASTZ`, `CASTS`** | 1 register + size (+64-bit immediate after alignment for LDI/LOAD/STORE) |
| U | `EncodeU(op, reg)` | `INC`, `DEC`, `NOT`, `PUSH`, `POP`, `CALL_IND`, `JMP_IND`, `WAKE_INT` | 1 register |
| J | `EncodeJ(op)` | `JMP`, `JZ`, `JNZ`, `JG`, `JL`, `JB`, `JA`, `CALL` | 64-bit address after alignment |
| - | `EncodeEND/NOP/RET/HALT/WAKE` | - | without operands |

**64-bit operands:** after the instruction - `Align8()`, then 8 bytes little-endian.

**`Decode(uint)`** - reverse decomposition (for debugging):
```csharp
InstructionEncoder.Decode(raw);   // "ADD r1, r2" / "LOAD.S32 r0, [data64]" / "CASTS.S16 r5"
```

### Nanasm assembler: data sections

**Section directives**

| Directive | Action |
|---|---|
| `.data`, `.bss`, `.section .data`, `.section .bss` | open the data section |
| `.text`, `.code`, `.section .text`, `.section .code` | close the data section |

`.bss` is semantically identical to `.data`.

**Data directives** (only inside `.data`/`.bss`)

| Directive | Alias | Width | Example | Result |
|---|---|---|---|---|
| `.byte` | `db` | 1 | `.byte 1, 2, 3` | `[01 02 03]` |
| `.byte` | - | 1 | `.byte "abc"` | `[61 62 63]` |
| `.word` | `dw` | 2 | `.word 0x1234` | `[34 12]` |
| `.dword` | `dd` | 4 | `.dword 0xDEADBEEF` | `[EF BE DE DE]` |
| `.quad` | `dq` | 8 | `.quad 0x...` | 8 bytes little-endian |
| `.ascii` | - | 1 | `.ascii "Hi"` | `[48 69]` |
| `.asciz` | `.string` | 1 (+NUL) | `.asciz "Hi"` | `[48 69 00]` |
| `.zero` | `.space` | N | `.zero 256` | 256 zero bytes |

`.quad` also accepts labels (8-byte entries only): each non-numeric token becomes a `DataRelocation`; the placeholder is patched with the absolute address in `DirectAssembler.Build()` or in `IRAssembler.EmitDataItem` from `labelAddresses`.

**Limitations**

| Limitation | Reason | What to do |
|---|---|---|
| `.data` is forbidden in inline-asm | `allowDataSection: false` | Move `.data` to a Nanasm file |
| `.align N` is not supported | `EmitData` always aligns to 8 | Rely on auto-8 |
| Little-endian only | Nantuc platform | - |

### Diagnostics: `DiagnosticData` and AOT

Diagnostic arguments - `ReadOnlySpan<DiagnosticData>` (not `object[]`):

```csharp
public readonly record struct DiagnosticData
{
    public string Text { get; }
}
```

What this gives for AOT:
- No boxing of `int`/`char`/enum.
- No virtual `Object.ToString()` - the string is already ready.
- `Enum.ToString()` in diagnostics is removed (`TokenTypeExtension.AsText` / `OpCode.AsText`).
- `Type.Name` is not passed to diagnostics.

**Bottom line:** `DiagnosticData` is fully AOT-safe.

### `DirectAssembler` vs `IRAssembler`

| | `DirectAssembler` | `IRAssembler` |
|---|---|---|
| Storage | `MemoryStream` + `BinaryWriter` | `List<AsmItem>` |
| Label patching | `_patches` in `Build()` | `labelAddresses` in the first pass (`ComputeLabelAddresses`) |
| IR | - | + |
| `HasNeed64IntData` check | only in `EmitInstruction64WithLabel` | in `EmitInstruction64` and `EmitInstruction64WithLabel` |
| Duplicate label validation | + | + |
| Two-pass Build | - | + (`Layout` -> `Emit`) |
| `.data` via `AssemblerParser` | + | + |
| `EmitData` | `Align8()` + `MarkLabel` + bytes + relocations | padding-`AsmData(alignment: 8)` + `MarkLabel` + `AsmData(data, alignment: 1, relocations)` |
| Padding buffer | `stackalloc byte[pad]` (0..7) per call | `stackalloc byte[PaddingChunkSize]` (64) in `PadTo`, written in chunks |
| `GetItems()` mutable | - | + (public `List<AsmItem>`) |

## What to fix

### XML

1. **[XML] AST hierarchy - without `///`.**
    Including `VariableNode.IsConst`/`IsPointedConst`, `ParameterNode.IsConst`/`IsPointedConst`, `FunctionNode.ReturnIsPointer`.

2. **[XML] `Parser` (all 6 partials) and `ExpressionGenerator`/`StatementGenerator` (all partials) - without `///`.**
    Especially `CheckConstTarget` (`ExpressionGenerator.Assignment.cs`), `GenerateIncrement` (`ExpressionGenerator.Increment.cs`), `GenerateAssignmentExpr` (`ExpressionGenerator.Assignment.cs`). The split into partials was done precisely for readability - a logical place to add `///` in the header of each partial.

3. **[XML] `CodeGenUtils` - without `///`.**
    `IsSignedType`, `EmitCastToType`, `GetAlignment(type, structTable)` (hard `8` for structs).

4. **[XML] `AssemblerParser` - the class header does not list `.data`, `allowDataSection`, `CASTZ`/`CASTS`.**
    File: `Asm/Parser/AssemblerParser.cs`. The class header mentions only the basic formats; the partials `.Lexing.cs`/`.Instructions.cs`/`.DataSection.cs`/`.Numbers.cs` have no `///` at all.
