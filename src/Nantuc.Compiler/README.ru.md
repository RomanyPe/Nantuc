# Nantuc.Compiler - README

> Компилятор Nantuc C -> байткод Nantuc: лексер, парсер, AST, кодогенератор с регистровой раскраской, ассемблер (два backend'а - прямой и IR) и инфраструктура оптимизаций.
> [← Корень](../README.ru.md), [Common](../../src/Nantuc.Common/README.ru.md), [Contracts](../../src/Nantuc.Contracts/README.ru.md), [Kernel](../../src/Nantuc.Kernel/README.ru.md)

## Содержание
- [Об этом модуле](#об-этом-модуле)
- [Дерево локального проекта](#дерево-локального-проекта)
- [API](#api)
- [Примеры для API](#примеры-для-api)
- [Приближенность модуля к пользователю](#приближенность-модуля-к-пользователю)
- [Особенная информация](#особенная-информация)
  - [Каталог AST-узлов](#каталог-ast-узлов)
  - [Переполнение узких целых типов](#переполнение-узких-целых-типов)
  - [Константность (`const`) - семантика и ограничения](#константность-const--семантика-и-ограничения)
  - [Метки, `goto` и computed goto](#метки-goto-и-computed-goto)
  - [Строковые литералы (`"..."`)](#строковые-литералы-)
  - [Ассемблер Nanasm: секции данных](#ассемблер-nanasm-секции-данных)
  - [Формат инструкции и `InstructionEncoder`](#формат-инструкции-и-instructionencoder)
  - [Диагностика: `DiagnosticData` и AOT](#диагностика-diagnosticdata-и-aot)
- [Что исправить](#что-исправить)

## Об этом модуле

`Nantuc.Compiler` - это frontend и backend компилятора платформы Nantuc. Frontend принимает исходник на Nantuc C (подмножество C: целочисленные типы, `struct`, указатели любой глубины (`int**`, `***p`), массивы, `sizeof`, **метки, `goto` и вычисляемый `goto *expr`**, `asm`-блоки, **`const`-квалификаторы**, **overflow-семантика узких целых**), строит AST и генерирует байткод через двухступенчатую схему: кодогенератор -> ассемблер -> 32-битные слова ISA. Backend - двухуровневый: либо прямая запись в `MemoryStream` (`DirectAssembler`), либо построение списка IR-инструкций (`IRAssembler`) с возможностью IR-оптимизаций.

Модуль зависит от `Common` (`OpCode`/`RegType`/`OpCodeSize`/`InstructionDecoder`), `Contracts` (`OptimizationId`/`OptimizationLogEntry`/`IReadOnlyLogOptimization`) и `Diagnostics` (`ErrorReporter`/`ErrorCode`, **`DiagnosticData`**). Сам по себе `unsafe`-кода не содержит - `stackalloc` только в `DirectAssembler.Align8` (0–7 байт, WAsm-safe).

Ключевые роли модуля:
- Frontend: `Lexer` (`Nantuc.Compiler.C.Lexer`), `Parser` (partial, 6 файлов, `Nantuc.Compiler.C.Parser`), **`Nantuc.Compiler.C.AST`** - 34 узла AST в отдельных файлах (`+` базовый `ASTNode` и `InlineAsmOperand.cs`, 36 файлов), `NantucCLanguageDefinition` (`Nantuc.Compiler.C`), **`TokenTypeExtension`** (`Nantuc.Compiler.C.Lexer`).
- Кодогенератор: `ExpressionGenerator` (partial, 14 файлов, `Nantuc.Compiler.C.CodeGenerator.Expression`), `StatementGenerator` (partial, 6 файлов + `StatementTypeResolver`, `Nantuc.Compiler.C.CodeGenerator.Statement`), `FunctionGenerator` (partial, 4 файла + `ConstantEvaluator`/`LocalVarCollector`/`FunctionLabelCollector`, `Nantuc.Compiler.C.CodeGenerator.FunctionGen`), `RegisterAllocator` + `CfgBuilder`/`Liveness`/`InterferenceGraph`/`CoalescingColorer` + `VariableAccessAnalyzer` + `RegisterAllocationResult` (`Nantuc.Compiler.C.CodeGenerator.RegistersAlloc`), `FunctionContext` + `SaveDepthEstimator` + `VariableLayoutBuilder` (`Nantuc.Compiler.C.CodeGenerator.FunctionCtx`), `VariableAccessor`, `GlobalMemoryManager`, `StringLiteralPool`, `CodeGenUtils`, `VarLocation`, `GlobalInfo` (`Nantuc.Compiler.C.CodeGenerator`), **overflow-касты через `CASTZ`/`CASTS`**.
- Ассемблер: `AssemblerBase` (абстракция, `Nantuc.Compiler.Asm.Base`), `DirectAssembler`/`AsmLanguageDefinition` (`Nantuc.Compiler.Asm`), **`AssemblerParser` - partial из 5 файлов** (`Nantuc.Compiler.Asm.Parser`), **`IRAssembler` - partial из 3 файлов** (`Nantuc.Compiler.Asm.IR.Emitеer`), `AsmExtensions`/`InstructionEncoder` (`Nantuc.Compiler.Asm.Utils`), IR-элементы - `AsmItem`/`AsmLabel`/`AsmData`/`AsmInstruction`/`IOptimizerIRRule`/`IROptimizer` (`Nantuc.Compiler.Asm.IR`).
  **`AssemblerParser` поддерживает секции `.data`/`.bss`/`.text`/`.code` и директивы данных** (`.byte`, `.word`, `.dword`, `.quad`, `.ascii`, `.asciz`, `.zero`).
- Оптимизации: `AstOptimizer`, `IROptimizer` - каркас с интерфейсами `IAstOptimizationRule`/`IOptimizerIRRule` (`Nantuc.Compiler.C.Optimizations` / `Nantuc.Compiler.Asm.IR`); **конкретных правил в этой партии нет**.
- Раскладка структур: `StructLayout`, `FieldInfo` (`Nantuc.Compiler.C`) - выравнивание полей по 8 байт, `Resolve` с итеративным разрешением зависимостей.
- Вспомогательное: **`WordRegexBuilder`** (`Nantuc.Compiler`) - единая точка построения `\b(...)\b`-регексов для `AsmLanguageDefinition` и `NantucCLanguageDefinition`.

## Дерево локального проекта

```
Nantuc.Compiler/
├── Nantuc.Compiler.csproj            # net10.0, refs Common+Contracts+Diagnostics
├── README.md
├── README.ru.md
├── WordRegexBuilder.cs               # Nantuc.Compiler - \b(...)\b regex builder (Asm + Nantuc C)
│
├── Asm/                              # Backend (namespace Nantuc.Compiler.Asm)
│   ├── AsmLanguageDefinition.cs      # Mnemonics/Registers (FrozenSet); regex'ы без Compiled
│   ├── DirectAssembler.cs                  # прямая запись в MemoryStream + патч меток
│   │
│   ├── Base/                         # Nantuc.Compiler.Asm.Base
│   │   ├── AssemblerBase.cs          # BaseAddress/ErrorReporter/SectionSize/DataSectionStart
│   │   └── DataRelocation.cs         # int Offset, string Label
│   │
│   ├── Parser/                       # Nantuc.Compiler.Asm.Parser
│   │   ├── AssemblerParser.cs        # поля, Assemble/Build, PendingData, [GeneratedRegex]
│   │   ├── AssemblerParser.Lexing.cs # ProcessLines/StripComments/секции/FlushPendingData;
│   │   │                             # NormalizeSizeExtension (GeneratedRegex, fast-path)
│   │   ├── AssemblerParser.Instructions.cs # ParseInstruction/SplitMnemonicAndSize/DispatchInstruction;
│   │   │                             # FormatR/FormatU/FormatIWithSize/FormatLDI/FormatJumpType/
│   │   │                             # FormatLOAD_STORE/FormatLOAD_IND_STORE_IND
│   │   ├── AssemblerParser.DataSection.cs # TryProcessDataDirective; TryAddIntegerData/StringData;
│   │   │                             # AddPendingData
│   │   └── AssemblerParser.Numbers.cs # ParseReg; TryParseSize; TryParseLong; ParseNumber; IsNumber
│   │
│   ├── IR/                           # Nantuc.Compiler.Asm.IR
│   │   ├── AsmItem.cs                # базовый IR-элемент
│   │   ├── AsmInstruction.cs         # авто-декодирует поля через InstructionDecoder
│   │   ├── AsmLabel.cs               # метка (Position)
│   │   ├── AsmData.cs                # данные с выравниванием (alignment)
│   │   ├── IOptimizerIRRule.cs
│   │   ├── IROptimizer.cs
│   │   │
│   │   └── Emitеer/                  # Nantuc.Compiler.Asm.IR.Emitеer
│   │       ├── IRAssembler.cs        # Emit*/MarkLabel/GetItems/Build (entry point)
│   │       ├── IRAssembler.Layout.cs # проход 1: ComputeLabelAddresses; AdvanceInstructionOffset
│   │       └── IRAssembler.Emit.cs   # проход 2: EmitItem/EmitInstructionItem/EmitDataItem/PadTo
│   │
│   └── Utils/                        # Nantuc.Compiler.Asm.Utils
│       ├── AsmExtensions.cs          # Emit* + EmitInstI на AssemblerBase
│       └── InstructionEncoder.cs     # Encode/Decode (вкл. CASTZ/CASTS)
│                                     # + extension-блоки на RegType/OpCode/OpCodeSize
│
└── C/                                # Frontend (namespace Nantuc.Compiler.C)
    ├── NantucCLanguageDefinition.cs    # Nantuc.Compiler.C - Keywords/Operators (FrozenSet)
    ├── StructLayout.cs               # Nantuc.Compiler.C - StructLayout (Dictionary), FieldInfo
    │
    ├── Lexer/                        # Nantuc.Compiler.C.Lexer
    │   ├── Lexer.cs                  # Tokenize(), позиционирование
    │   ├── Lexer.Trivia.cs           # пробелы и комментарии
    │   ├── Lexer.Literals.cs         # идентификаторы, числа, строки, символы
    │   ├── Lexer.Operators.cs        # операторы (табличный разбор)
    │   ├── Token.cs                  # Token (Type/Value/Line/Column)
    │   ├── TokenType.cs              # enum TokenType (+ Arrow)
    │   └── TokenTypeExtension.cs     # extension(TokenType).AsText - switch без рефлексии
    │
    ├── Parser/                       # Nantuc.Compiler.C.Parser
    │   ├── Parser.cs                 # partial class Parser - поля, Parse(), Advance(), Expect()
    │   ├── Parser.TopLevel.cs        # struct / #include / extern / global / function
    │   ├── Parser.Declarations.cs    # ParseDeclSpec/ParseDeclarators/ParseVariableTail/ParseFunction
    │   ├── Parser.Expressions.cs     # ParseAssignment..ParsePrimary (13 уровней приоритета)
    │   ├── Parser.Literals.cs        # литералы + раскрытие escape в строке (ParseStringText)
    │   └── Parser.Statements.cs      # ParseBlock/If/While/DoWhile/For/Return/Break/Continue/Goto/метки/Asm
    │
    ├── AST/                          # Nantuc.Compiler.C.AST
    │   ├── ASTNode.cs
    │   ├── ProgramNode.cs
    │   ├── StructDeclNode.cs
    │   ├── FunctionNode.cs           # + ReturnIsPointer
    │   ├── ParameterNode.cs          # + IsConst/IsPointedConst
    │   ├── VariableNode.cs           # + IsConst/IsPointedConst
    │   ├── BlockNode.cs
    │   ├── IfNode.cs / WhileNode.cs / DoWhileNode.cs / ForNode.cs
    │   ├── ReturnNode.cs / BreakNode.cs / ContinueNode.cs / InlineAsmNode.cs
    │   ├── LabelNode.cs / GotoNode.cs / ComputedGotoNode.cs
    │   ├── LabelAddressNode.cs       # &&label -> адрес метки (void*)
    │   ├── NumberNode.cs / IdentifierNode.cs
    │   ├── StringLiteralNode.cs      # "..." -> адрес статического char[] (Text, Length)
    │   ├── AssignmentNode.cs         # Name, IndexExpr, LValue, CompoundOp
    │   ├── BinaryOpNode.cs / UnaryOpNode.cs / IncrementNode.cs
    │   ├── FunctionCallNode.cs / IndirectCallNode.cs
    │   ├── ArrayAccessNode.cs / AddressOfNode.cs / DereferenceNode.cs
    │   ├── MemberAccessNode.cs       # IsArrow
    │   ├── SizeofTypeNode.cs / SizeofExprNode.cs   # PointerLevel
    │   └── CastNode.cs                 # TypeName + PointerLevel
    │
    ├── CodeGenerator/                # Nantuc.Compiler.C.CodeGenerator
    │   ├── CodeGenUtils.cs           # размеры/выравнивание + имена T*/T** + EmitCastToType
    │   ├── GlobalInfo.cs             # + IsSigned/PointedType
    │   ├── GlobalMemoryManager.cs    # реестр глобалов, IsSigned вычисляется
    │   ├── StringLiteralPool.cs      # "..." -> __str_N в .data, интернирование, UTF-16LE
    │   ├── VariableAccessor.cs       # load/store с канонизацией через CASTZ/CASTS
    │   ├── VarLocation.cs            # Type + PointedType (T*...) + IsSigned
    │   │
    │   ├── FunctionCtx/              # Nantuc.Compiler.C.CodeGenerator.FunctionCtx
    │   │   ├── FunctionContext.cs    # контекст + ReturnSize/ReturnIsSigned/ReturnIsVoid
    │   │   ├── SaveDepthEstimator.cs # оценка ExpressionSaveDepth по AST (чистая функция)
    │   │   └── VariableLayoutBuilder.cs # VarInfo -> VarLocation (стек/регистр)
    │   │
    │   ├── FunctionGen/              # Nantuc.Compiler.C.CodeGenerator.FunctionGen
    │   │   ├── FunctionGenerator.cs           # оркестратор
    │   │   ├── FunctionGenerator.DataSection.cs # эмиссия данных (глобалы + строковые литералы + pseudo-params)
    │   │   ├── FunctionGenerator.Prologue.cs  # пролог + маршалинг параметров
    │   │   ├── FunctionGenerator.Epilogue.cs  # эпилог
    │   │   ├── ConstantEvaluator.cs           # свёртка констант в инициализаторах
    │   │   ├── LocalVarCollector.cs           # обход AST для сбора локальных переменных
    │   │   └── FunctionLabelCollector.cs      # проверка и уникальные asm-имена меток функции
    │   │
    │   ├── RegistersAlloc/           # Nantuc.Compiler.C.CodeGenerator.RegistersAlloc
    │   │   ├── RegisterAllocator.cs           # оркестратор (public API): CFG -> liveness -> раскраска, spill-цикл
    │   │   ├── CfgBuilder.cs                  # AST -> базовые блоки (IrInstruction), RPO
    │   │   ├── Liveness.cs                    # fixpoint LiveIn/LiveOut по RPO
    │   │   ├── InterferenceGraph.cs           # интерференция + moves + цена спилла (глубина цикла)
    │   │   ├── CoalescingColorer.cs           # simplify/freeze/coalesce/spill
    │   │   ├── VariableAccessAnalyzer.cs      # AST-walker'ы (def/use, address-taken)
    │   │   └── RegisterAllocationResult.cs    # VarToRegister + UsedRegisters + ElideCopies/DeadAfterUse
    │   │
    │   ├── Expression/               # Nantuc.Compiler.C.CodeGenerator.Expression
    │   │   ├── ExpressionGenerator.cs            # корень + GenerateExpression(expr[, targetReg])
    │   │   ├── ExpressionGenerator.Arrays.cs     # ArrayAccess/StoreR0ToArrayElement
    │   │   ├── ExpressionGenerator.Assignment.cs # GenerateAssignmentExpr + CheckConstTarget
    │   │   ├── ExpressionGenerator.Binary.cs     # GenerateBinaryOp + logical/compare
    │   │   ├── ExpressionGenerator.Calls.cs      # FunctionCall/IndirectCall + call-site касты
    │   │   ├── ExpressionGenerator.Cast.cs       # касты (+ no-op для указателей)
    │   │   ├── ExpressionGenerator.Conditions.cs # GenerateCondition (&&/||, сравнения, bool-контекст)
    │   │   ├── ExpressionGenerator.Helpers.cs    # SaveRegToStack/RestoreRegFromStack
    │   │   ├── ExpressionGenerator.Increment.cs  # GenerateIncrement (+ шаг для lvalue-указателя)
    │   │   ├── ExpressionGenerator.MemberAccess.cs # GenerateMemberAddress + arrow/dot
    │   │   ├── ExpressionGenerator.PointerOps.cs # & / * + резолвер pointed-типа (T*, T**)
    │   │   ├── ExpressionGenerator.Signedness.cs # IsExpressionSigned
    │   │   ├── ExpressionGenerator.Sizeof.cs     # SizeofType/SizeofExpr (через резолвер)
    │   │   └── ExpressionGenerator.Unary.cs      # GenerateUnaryOp (-, !, ~)
    │   │
    │   └── Statement/                # Nantuc.Compiler.C.CodeGenerator.Statement
    │       ├── StatementGenerator.cs             # корень + switch по узлам
    │       ├── StatementGenerator.Assignments.cs # GenerateAssignment (4 lvalue-ветки)
    │       ├── StatementGenerator.CompoundAssignments.cs # x op= / arr[i] op= / *p op= / obj.f op=
    │       ├── StatementGenerator.ControlFlow.cs # If/While/DoWhile/For/Break/Continue/Return
    │       ├── StatementGenerator.Declarations.cs # объявления локальных + init
    │       ├── StatementGenerator.InlineAsm.cs   # InlineAsmNode -> new AssemblerParser()
    │       └── StatementTypeResolver.cs          # IsArrayElemSigned/IsPointedSigned/IsFieldSigned
    │
    └── Optimizations/                # Nantuc.Compiler.C.Optimizations
        ├── AstOptimizer.cs           # + OptimizationResult (IRogOptimization)
        ├── IAstOptimizationRule.cs
        └── ILogOptimization.cs       # IRogOptimization - контракт лога (имя файла историческое)
```

Замечания по организации:
- Frontend (`C/*`) знает про байткод через `OpCode`/`RegType`/`OpCodeSize`, но не про `DirectAssembler`/`IRAssembler` - кодогенератор работает через `AssemblerBase`-extension-методы из `Utils/AsmExtensions.cs`/`Utils/InstructionEncoder.cs`.
- **AST-узлы вынесены в отдельный namespace `Nantuc.Compiler.C.AST` и физически разложены по файлам в `C/AST/`** (по одному узлу на файл, кроме базового `ASTNode.cs`).
- **`Lexer` разложен по папке `C/Lexer/`** (`Nantuc.Compiler.C.Lexer`): `Lexer` + 3 partial'а + `Token` + `TokenType` + `TokenTypeExtension`.
- **`Parser` - partial class из 6 файлов в `C/Parser/`** (`Nantuc.Compiler.C.Parser`). Публичный API один - `Parse()`; partial-разбиение только для читаемости.
- **`ExpressionGenerator` - partial class из 14 файлов в `CodeGenerator/Expression/`** (`Nantuc.Compiler.C.CodeGenerator.Expression`). **`StatementGenerator` - partial class из 6 файлов в `CodeGenerator/Statement/`** (`Nantuc.Compiler.C.CodeGenerator.Statement`) + `StatementTypeResolver.cs`. Разбиение сделано для XML-документации и навигации; API-методы не изменились.
- **`FunctionGenerator` - partial class из 4 файлов в `CodeGenerator/FunctionGen/`** (`Nantuc.Compiler.C.CodeGenerator.FunctionGen`): оркестратор + DataSection + Prologue + Epilogue; вспомогательные классы в той же папке: `ConstantEvaluator`, `LocalVarCollector`.
- **`FunctionContext`/`SaveDepthEstimator`/`VariableLayoutBuilder` - в `CodeGenerator/FunctionCtx/`** (`Nantuc.Compiler.C.CodeGenerator.FunctionCtx`).
- **`RegisterAllocator`/`CfgBuilder`/`Liveness`/`InterferenceGraph`/`CoalescingColorer`/`VariableAccessAnalyzer`/`RegisterAllocationResult` - в `CodeGenerator/RegistersAlloc/`** (`Nantuc.Compiler.C.CodeGenerator.RegistersAlloc`).
- Два backend'а: `DirectAssembler` (прямой, `MemoryStream` + `BinaryWriter`) и `IRAssembler` (список `AsmItem`). `AssemblerParser` работает с любым через `AssemblerBase`.
- **`AssemblerParser` - partial class из 5 файлов в `Asm/Parser/`** (`Nantuc.Compiler.Asm.Parser`): `AssemblerParser.cs` (поля, `Assemble`/`Build`, `PendingData`, `[GeneratedRegex]`), `.Lexing.cs` (строки/комментарии/секции + `NormalizeSizeExtension` + `FlushPendingData`), `.Instructions.cs` (разбор мнемоник + `Format*` хелперы), `.DataSection.cs` (директивы данных), `.Numbers.cs` (регистры/числа). Публичный API - `Assemble(...)`/`Build(...)`.
- **`IRAssembler` - partial class из 3 файлов в `Asm/IR/Emitеer/`** (`Nantuc.Compiler.Asm.IR.Emitеer`): `IRAssembler.cs` (Emit*/MarkLabel/GetItems/Build), `.Layout.cs` (проход 1: `ComputeLabelAddresses`), `.Emit.cs` (проход 2: `EmitItem`/`EmitInstructionItem`/`EmitDataItem`/`PadTo`/`ResolveJumpTarget`).
- Оптимизации: `AstOptimizer` (AST-level) и `IROptimizer` (IR-level) - оба каркасы, ждут конкретных правил.
- **`TokenTypeExtension.AsText`** - единственное место, где `TokenType` превращается в строку; используется везде в диагностике вместо `Enum.ToString()` (AOT-safe, без рефлексии, без боксинга).
- **`WordRegexBuilder`** (`Nantuc.Compiler`) - единая точка построения `\b(...)\b`-паттернов; используется `AsmLanguageDefinition` и `NantucCLanguageDefinition`, чтобы формы не разъезжались.
- **`AsmLanguageDefinition.Mnemonics`/`Registers`** - источник истины для Nanasm-скриптов.

## API

### Общая картина

| Тип | Namespace | Вид | Назначение |
|---|---|---|---|
| `ASTNode` + 34 наследника | `C.AST` | `abstract class` / `class` | Иерархия AST. Полный каталог - в разделе [Каталог AST-узлов](#каталог-ast-узлов) |
| `Lexer` | `C.Lexer` | `partial class` | Токенизация; `Token`, `TokenType`; **3-символьные операторы `<<=`/`>>=`**; `**`/`!!` - два токена (единого оператора нет) |
| `TokenTypeExtension` | `C.Lexer` | `static class` | `extension(TokenType).AsText` - ручной switch, AOT-safe |
| `Parser` | `C.Parser` | `partial class` (6 файлов) | Recursive descent -> `ProgramNode`; **`ParseDeclSpec` -> `(type, pointerLevel, prefixConst, ptrConst)`** (`int**`), **`ParseFunction(..., isReturnPointer)`** |
| `NantucCLanguageDefinition` | `C` | `static class` | `Keywords`/`Operators` (`FrozenSet`); `const` в `Keywords`; `KeywordRegex` строится из `Keywords` |
| `StructLayout` / `FieldInfo` | `C` | `class` / `record` | Раскладка структур; `_fields` - `Dictionary<string, FieldInfo>` |
| `WordRegexBuilder` | `Nantuc.Compiler` | `static class` | `Build(FrozenSet<string>)` -> `\b(...)\b` regex (AOT-safe, без `Compiled`) |
| `CodeGenUtils` | `C.CodeGenerator` | `static class` | `GetSizeForType`/`GetSizeInBytes`/`IsPrimitiveType`/`IsSignedType`; **`IsPointerTypeName`/`PeelPointer`/`PointerLevel`/`MakePointer`** (`int*`, `int**`); extension `EmitCastToType`, `EmitMultiplyByConstant` |
| `VariableAccessor` | `C.CodeGenerator` | `class` | `LoadToRegister`/`StoreFromRegister` с **`EmitCastToType`** после LOAD и после MOV в home-регистр |
| `GlobalMemoryManager` | `C.CodeGenerator` | `class` | `Allocate`/`Contains`/`GetInfo`/`GetLabel`; **`IsSigned` вычисляется в `Allocate`** |
| `GlobalInfo` | `C.CodeGenerator` | `struct` | Метаданные глобала; **`IsSigned`**, `PointedType` (может оканчиваться на `*`) |
| `VarLocation` | `C.CodeGenerator` | `class` | Метаданные переменной; `Type` (базовое имя) + `PointedType` (`int**p` -> `"int*"`) + **`IsSigned`** |
| `FunctionContext` | `C.CodeGenerator.FunctionCtx` | `class` | `Create(...)` -> `VarMap`, `TotalLocalSize`, `SaveAreaSize`; **`ReturnSize`/`ReturnIsSigned`/`ReturnIsVoid`**, **`VarLocation.IsSigned`**; `UserLabels` (метка -> уникальное asm-имя) |
| `SaveDepthEstimator` | `C.CodeGenerator.FunctionCtx` | `static class` | `Estimate(ASTNode)` - максимальная глубина `ExpressionSaveDepth` |
| `VariableLayoutBuilder` | `C.CodeGenerator.FunctionCtx` | `internal static class` | `VarInfo` -> `VarLocation` (регистр или стек); вычисляет `Type`/`TypeSize`/`IsSigned`/`StructTypeName` |
| `ExpressionGenerator` | `C.CodeGenerator.Expression` | `partial class` (14 файлов) | Генерация выражений; **`GenerateAssignmentExpr` с 4 lvalue-ветками**, **`CheckConstTarget`** (internal), **overflow-касты**, **резолвер указателей (`T*`, `T**`)** |
| `StatementGenerator` | `C.CodeGenerator.Statement` | `partial class` (6 файлов) | Генерация операторов; **вызывает `_exprGen.CheckConstTarget`**; **overflow-касты на всех lvalue** |
| `StatementTypeResolver` | `C.CodeGenerator.Statement` | `static class` | `IsArrayElemSigned`/`IsPointedSigned`/`IsFieldSigned`; `GetPointedSize`/`GetPointed` делегируют в `ExpressionGenerator.ResolvePointedType`; `ResolveRootStructType` понимает `(*p).f`/`(*pp)->f` |
| `FunctionGenerator` | `C.CodeGenerator.FunctionGen` | `partial class` (4 файла) | `Generate(ProgramNode)`, пролог/эпилог; **каст аргументов r0..r3 и pseudo-globals**; `FunctionLabelCollector` собирает метки и выдаёт уникальные asm-имена |
| `ConstantEvaluator` | `C.CodeGenerator.FunctionGen` | `internal static class` | `Evaluate(ASTNode, structTable, er)` - свёртка констант для data-секции |
| `LocalVarCollector` | `C.CodeGenerator.FunctionGen` | `internal static class` | `Collect(BlockNode)` -> `Dictionary<string, VariableNode>` |
| `RegisterAllocator` | `C.CodeGenerator.RegistersAlloc` | `static partial class` | `AllocateRegisters(...)` -> `RegisterAllocationResult`; конвейер: `CfgBuilder` -> `Liveness` -> `InterferenceGraph` -> `CoalescingColorer` + spill-цикл |
| `CfgBuilder` | `C.CodeGenerator.RegistersAlloc` | `internal sealed class` | AST -> базовые блоки (`IrInstruction`: defs/uses/IsCopy/LiveOut), рёбра `goto` и computed goto, порядок RPO |
| `Liveness` | `C.CodeGenerator.RegistersAlloc` | `internal static class` | `Run(rpo, tracked)` - fixpoint `LiveIn`/`LiveOut` по RPO |
| `InterferenceGraph` | `C.CodeGenerator.RegistersAlloc` | `internal sealed class` | Смежность + moves + цена спилла (`10^loopDepth`) |
| `CoalescingColorer` | `C.CodeGenerator.RegistersAlloc` | `internal sealed class` | simplify/freeze/spill + coalescing копий; результат `Color`/`Spills`/`CoalescedCount` |
| `VariableAccessAnalyzer` | `C.CodeGenerator.RegistersAlloc` | `internal static class` | `CollectAddressTakenVars` - имена `x` с `&x` (анализ def/use теперь в `CfgBuilder`) |
| `RegisterAllocationResult` | `C.CodeGenerator.RegistersAlloc` | `class` | `VarToRegister`, `UsedRegisters`, `ElideCopies`, `DeadAfterUse`, `SpillCount`, `CoalescedCount` |
| `AstOptimizer` | `C.Optimizations` | `class` | `Add`/`Insert`/`Remove`/`Optimize(ProgramNode)` -> `IEnumerable<IReadOnlyLogOptimization>` |
| `IAstOptimizationRule` / `IRogOptimization` | `C.Optimizations` | `interface` | Контракт правила / контракт лога (`IRogOptimization : IReadOnlyLogOptimization` из `Nantuc.Contracts`) |
| `OptimizationResult` | `C.Optimizations` (файл `AstOptimizer.cs`) | `class : IRogOptimization` | Простая реализация лога |
| `AssemblerBase` | `Asm.Base` | `abstract class` | `Build`/`EmitInstruction`/`EmitInstruction64`/`EmitInstruction64WithLabel`/`EmitJump`/`EmitJumpToAbsolute`/`MarkLabel`/`EmitData`; свойства `BaseAddress`/`ErrorReporter`/`CodeSectionSize`/`DataSectionStart`/`DataSectionSize` |
| `DataRelocation` | `Asm.Base` | `readonly record struct` | `int Offset, string Label` |
| `DirectAssembler` | `Asm` | `class : AssemblerBase` | Прямая запись; `_patches`; `DataSection*`/`CodeSectionSize` в `Build()` |
| `AssemblerParser` | `Asm.Parser` | `partial class` (5 файлов) | `Assemble(code, baseAddress, ErrorReporter)`, `Build(code, asm)`, `Assemble(code, asm, allowDataSection)`; секции `.data`/`.bss`/`.text`/`.code`; **`FormatIWithSize` для `CASTZ`/`CASTS`**; `PendingData`; `[GeneratedRegex]` для `NormalizeSizeExtension` |
| `AsmLanguageDefinition` | `Asm` | `static class` | `Mnemonics`/`Registers` (`FrozenSet`); regex'ы без `Compiled` |
| `IRAssembler` | `Asm.IR.Emitеer` | `partial class : AssemblerBase` (3 файла) | `GetItems()`, двухпроходный `Build()`, padding-`AsmData`; `stackalloc byte[7]` в `Build()` |
| `AsmItem`/`AsmLabel`/`AsmData`/`AsmInstruction` | `Asm.IR` | `class` | IR-элементы (каждый в своём файле); `AsmInstruction` авто-декодирует поля через `InstructionDecoder` |
| `IOptimizerIRRule` | `Asm.IR` | `interface` | `TryOptimize(items, index, passCount, out newIndex)`, `GetLogs()`, `Clear()` |
| `IROptimizer` | `Asm.IR` | `class` | `Optimize(items, maxPasses = 5)` - до неподвижной точки; `Clear()` на входе |
| `InstructionEncoder` | `Asm.Utils` | `static class` | `Encode`/`EncodeR`/`EncodeI`/`EncodeU`/`EncodeJ` + `EncodeLDI`/...; **`Decode(uint)`** с case'ами для `CASTZ`/`CASTS`; extension-блоки |
| `AsmExtensions` | `Asm.Utils` | `static class` | `EmitMov`/.../`EmitJmpInd`/`EmitInstI`/`EmitInstR`/`EmitInstU`/`EmitInstJ`/`EmitInstWithData` |

### Frontend

**`Lexer(source, ErrorReporter)`** (`Nantuc.Compiler.C.Lexer`) - `Tokenize() -> List<Token>`. Поддерживает `//`/`/* */`, hex (`0x`), char/string-литералы, `->` как отдельный `TokenType.Arrow`. **3-символьные операторы `<<=`/`>>=` распознаются в `ReadOperator` до проверки на 2-символьные** - иначе `x >>= 1` режется на `>>` + `=` и падает в `Parser.ParseAssignment`. `**` и `!!` - **не отдельные токены** (две подряд идущие односимвольные операции): именно это позволяет разобрать `int **p`, `**p` и `!!x`. `Peek(offset = 1)` - единственный lookahead. Разложен по `C/Lexer/` (`Lexer.cs` + `.Trivia.cs` + `.Literals.cs` + `.Operators.cs` + `Token.cs` + `TokenType.cs` + `TokenTypeExtension.cs`).

**`Parser(tokens, ErrorReporter)`** (`Nantuc.Compiler.C.Parser`) - `partial class` из 6 файлов в `C/Parser/`. Публичный контракт - `Parse() -> ProgramNode` (namespace `Nantuc.Compiler.C.AST`); остальные методы - `private`/`internal`, распределены по partial'ам:
- `Parser.cs` - корень (конструктор, поля, `Parse()`, `Advance()`, `Expect()`).
- `Parser.TopLevel.cs` - `Parse()`: `struct`, `#include`, `extern`, функции, глобалы; `_structNames` пополняется по мере встречи.
- `Parser.Declarations.cs` - `ParseDeclSpec` (возвращает `pointerLevel`, т.е. `int p`/`int *p`/`int **p`) / `ParseDeclarators` / `ParseVariableTail` / `ParseFunction(type, name, isReturnPointer)`.
- `Parser.Expressions.cs` - `ParseAssignment` -> `ParseLogicalOr` -> `ParseLogicalAnd` -> `ParseBitwiseOr`/`Xor`/`And` -> `ParseEquality` -> `ParseRelational` -> `ParseShift` -> `ParseAdditive` -> `ParseMultiplicative` -> `ParseUnary` -> `ParsePrimary`.
- `Parser.Statements.cs` - `ParseBlock`/`ParseBody`/`ParseIf`/`ParseWhile`/`ParseDoWhile`/`ParseFor`/`ParseReturn`/`ParseBreak`/`ParseContinue`/`ParseGoto`/`ParseLabel`/`ParseInlineAsm`; пустой оператор `;` пропускается, `goto *expr` и `label:` распознаются здесь.
- `Parser.Literals.cs` - `ParseStringText` (раскрытие escape -> `string`), `ParseStringToNodes` (`char s[] = "..."`), `ParseStringAtom` (`"..."` как выражение), `ParseCharLiteral`/`ParseHexChar`.

`Parse` обрабатывает:
- `struct Name { ... };` - `_structNames` пополняется по мере встречи, поддерживаются и `Name`, и `struct Name`.
- `#include "path"` - добавляется в `IncludesList`.
- `extern <type> <name>(<params>);` - `FunctionNode` с `IsExternal = true`, `Body = null!`.
- Функции и глобальные переменные через `ParseDeclSpec`/`ParseDeclarators`.
- `asm { ... }` - `InlineAsmNode` с текстом.
- `label:` - `LabelNode`; `goto name;` - `GotoNode`; `goto *expr;` - `ComputedGotoNode`; `&&label` в `ParseUnary` - `LabelAddressNode` (GNU C labels as values). `&&` в обычной бинарной позиции остаётся логическим И.
- Постфиксные `++`/`--`, `.`/`->`, `[i]`, `(args)` - в цикле `ParsePrimary` (в `Parser.Expressions.cs`).
- `sizeof` - в `ParseUnary`, включая `sizeof(const T)`, `sizeof(const T*)` и любую глубину: `sizeof(int**)`.
- `const`-квалификаторы - `ParseDeclSpec`.
- **`ParseFunction(type, name, isReturnPointer)` - `isReturnPointer` пробрасывается в `FunctionNode.ReturnIsPointer`** (нужно для overflow-каста `return`).
- **Касты к примитивам** - выражения вида `(byte)300` округлит его до `44`; `*(int*)e` поддерживается (разыменование приведения), привидения к пользовательским структурам не поддерживаются

**AST-иерархия (`Nantuc.Compiler.C.AST`)** - 34 класса узлов (`+` абстрактный `ASTNode` и `InlineAsmOperand.cs`, 36 файлов), разложены по файлам в `C/AST/`. Базовый `ASTNode` - единственное абстрактное свойство `NameNode` (`=> nameof(XxxNode)`). `AssignmentNode` содержит `LValue`, `CompoundOp`, `IndexExpr`. `VariableNode` содержит `IsPointer`/`PointedType`/`IsArray`/`ArraySize`/`ArrayInitializer` + `IsConst`/`IsPointedConst`. `ParameterNode` + `IsConst`/`IsPointedConst`. **`FunctionNode` - `LocalSize`, `IsExternal`, `ReturnIsPointer`**. Узлы меток: `LabelNode(Name)`, `GotoNode(Target)`, `ComputedGotoNode(Target)`, `LabelAddressNode(Label)`.

**`TokenTypeExtension`** (`Nantuc.Compiler.C.Lexer`) - `extension(TokenType).AsText` возвращает читаемое имя через ручной `switch`, без `Enum.ToString()`. Используется во всех сообщениях парсера - **AOT-safe, без рефлексии, без боксинга**.

**`NantucCLanguageDefinition`** (`Nantuc.Compiler.C`) - `Keywords`/`Operators` (`FrozenSet`), `const` в `Keywords`, `KeywordRegex` строится из `Keywords` через `WordRegexBuilder`.

**`WordRegexBuilder`** (`Nantuc.Compiler`) - `Build(FrozenSet<string>, RegexOptions)` -> `new($@"\b({string.Join("|", words)})\b", options)`. Единая точка для `AsmLanguageDefinition` и `NantucCLanguageDefinition`; **намеренно без `[GeneratedRegex]`**, чтобы не хардкодить паттерн (см. историю drift'а в `NantucCLanguageDefinition`).

### Кодогенератор

**`FunctionGenerator.Generate(ProgramNode)`** (`Nantuc.Compiler.C.CodeGenerator.FunctionGen`) - последовательность:
1. `GlobalMemoryManager` + `Allocate` для всех `GlobalVarNodes`, `IsConst`/`IsPointedConst`/`IsSigned` вычисляются автоматически.
2. `_functionTable` заполняется из `FunctionNodes`.
3. `MarkLabel("__global_init")` + `GenerateGlobalInit` - инициализация глобалов (только скаляры, структуры пропускаются).
4. `EmitJmp("func_main")`.
5. `GenerateFunction` для каждой не-external функции: `FunctionLabelCollector.Collect` проверяет метки и заранее выдаёт каждой уникальное ассемблерное имя, затем prologue -> `GenerateBlock` -> epilogue.
6. `EmitData` для глобалов (с `ArrayInitializer`).
7. `EmitData` для pseudo-globals параметров 4+.

**`FunctionContext.Create`** (`Nantuc.Compiler.C.CodeGenerator.FunctionCtx`) - вычисляет:
- `VarMap`: `VarLocation` для каждого параметра и локальной переменной, включая `Type` (базовое имя), `PointedType` (`int**p` -> `"int*"`) и **`IsSigned`** (для non-pointer, non-struct) - через `VariableLayoutBuilder.Build`.
- `TotalLocalSize` - суммарный размер стековых переменных, выровненный по 8.
- `SaveAreaSize = (SaveDepthEstimator.Estimate(body) + 1) * 8`.
- `UsedRegisters` - регистры из `RegisterAllocator`.
- **`ReturnSize`/`ReturnIsSigned`/`ReturnIsVoid`** - для каста `return` в `GenerateReturn`.
- `UserLabels` - словарь «пользовательская метка -> asm-имя»; заполняется `FunctionLabelCollector` перед кодогенерацией. Это отдельное от `VarMap` пространство имён.

**`SaveDepthEstimator`** (`Nantuc.Compiler.C.CodeGenerator.FunctionCtx`) - чистая функция `Estimate(ASTNode?) -> int`; по каждому узлу возвращает оценку максимальной глубины `ExpressionSaveDepth`. Каждый `SaveSlot` в switch соответствует одному одновременно занятому save-слоту (см. `ExpressionGenerator.SaveRegToStack`). Легко тестируется отдельно (`ExpressionSaveDepth` должен покрывать каждый новый узел AST).

**`VariableLayoutBuilder`** (`Nantuc.Compiler.C.CodeGenerator.FunctionCtx`) - `internal static class`. `Build(VarInfo, stackOffset, allocation, structTable, er, out consumedBytes)` -> `VarLocation`. Логика: если переменная - скаляр/не массив/не структура и `RegisterAllocator` дал регистр -> `MakeRegisterLocation`; иначе -> `MakeStackLocation` (с `Type`/`TypeSize`/`StructTypeName`/`IsSigned`/`PointedType`).

**`RegisterAllocator.AllocateRegisters`** (`Nantuc.Compiler.C.CodeGenerator.RegistersAlloc`) - CFG + liveness + coalescing-раскраска:
- Кандидаты - параметры/локальные, которые не массивы, не указатели и не структуры; **переменные, чей адрес берётся (`&x`), исключаются** (`VariableAccessAnalyzer.CollectAddressTakenVars`).
- Резервирует `r0..r4`, `r27`, `rFL`, `rSP`, `rHP`, `rIP` - **22 доступных** (`r5..r26`).
- Конвейер: `CfgBuilder.Build(func)` (базовые блоки + RPO + рёбра `goto`/computed goto) -> `Liveness.Run` (fixpoint LiveIn/LiveOut) -> `InterferenceGraph.Build` (смежность + moves + цена спилла по глубине цикла) -> `CoalescingColorer.Run()` (simplify/freeze/coalesce/spill). `goto L` добавляет ребро в блок метки `L`; `goto *expr` - рёбра во все метки функции, чей адрес берётся через `&&label`. Liveness работает с несводимыми графами, поэтому метки внутри циклов и переходы в обход структурированных конструкций учитываются.
- Spill-цикл: вытесненные переменные убираются из tracked-множества, конвейер повторяется для остальных.
- Возвращает `RegisterAllocationResult`: `VarToRegister`, `UsedRegisters`, `ElideCopies` (склеенные копии), `DeadAfterUse`, `SpillCount`, `CoalescedCount`.

**`VariableAccessAnalyzer`** (`Nantuc.Compiler.C.CodeGenerator.RegistersAlloc`) - `CollectAddressTakenVars`: имена `x`, к которым применён `&x` (такие переменные не участвуют в раскраске); обход заходит и в выражение цели `goto *expr`. Позиции def/use теперь считает `CfgBuilder` по базовым блокам.

**`ExpressionGenerator`** - `partial class` из 14 файлов (namespace `Nantuc.Compiler.C.CodeGenerator.Expression`, папка `Expression/`). Публичный API один - `GenerateExpression(expr)` (в `r0`) и `GenerateExpression(expr, targetReg)`; внутри распределено по partial'ам:
- `ExpressionGenerator.cs` - корень + `GenerateExpression(expr)` / `GenerateExpression(expr, targetReg)`; `LabelAddressNode` -> `LDI targetReg, asm_имя_метки`.
- `ExpressionGenerator.Assignment.cs` - `GenerateAssignmentExpr(assign, targetReg)` - **assignment-as-expression** (результат = новое значение). Покрывает:
  - `arr[i] = value` (через `StoreR0ToArrayElement`)
  - `*ptr = value` (через `GenerateExpression(operand, r0)` + `STORE_IND`)
  - `obj.field = value` (через `GenerateMemberAddress(member, r0)` + `STORE_IND`)
  - `x = value` (через `StoreFromRegister`)
  - compound: `arr[i] op= value`, `*p op= value`, `obj.f op= value`, `x op= value` - через `GenerateCompoundAssignmentExpr` -> `GenerateCompoundIndirectExpr` / `GenerateCompoundIdentExpr`.
  - **`CheckConstTarget` (internal) в начале** - единая точка проверки `const`.
  - **`EmitCastToType` после каждой записи** - overflow для узких типов.
- `ExpressionGenerator.Binary.cs` - `GenerateBinaryOp`:
  - Сравнения - `Cmp` + прыжки -> `1`/`0`.
  - `&&`/`||` - `GenerateLogicalAndOr`, результат в `r0`, потом `Mov(targetReg, r0)`.
  - Свёртка констант: `NumberNode op NumberNode`.
  - Оптимизация `targetReg == левый операнд`: правый в `r1`/`r2`, `ApplyPointerArithmeticScaling` для `+`/`-` с указателями.
  - Указательная арифметика: `ptr ± int` - масштабирование `int` на `sizeof(*ptr)`; `int + ptr` - то же. `ptr - ptr` не масштабируется.
- `ExpressionGenerator.PointerOps.cs` - `GenerateAddressOf` + `GenerateDereference` + резолвер pointed-типа.
  - `&&label` (`LabelAddressNode`) имеет тип `"void*"`: его можно присваивать указателям, хранить в массиве/таблице, передавать в вызовы и сравнивать как беззнаковый адрес.
  - **Указатели любой глубины:** `*p`, `**p`, `***p`. Тип - строка в C-нотации (`"int"`, `"int*"`, `"int**"`), уровень - число хвостовых `*`. `ResolvePointedType(expr)` = `TryResolveExprType(expr)` -> снять один `*` -> `GetSizeForType`.
  - `int **p` -> `PointedType = "int*"`: `*p` - загрузка 8 байт, `**p` - 4 байта. `sizeof(*pp) == 8`, `sizeof(**pp) == 4`; `sizeof(*sp)` для `struct S *sp` - `StructLayout.Size`.
  - `CodeGenUtils.GetSizeForType` отображает любой `T*...` в `S64`, поэтому разыменование/присваивание/compound/индексация/инкремент/арифметика/`sizeof` не требуют кода на каждый уровень.
  - `&` работает для переменных, `*expr` (`&*e == e`), элементов массивов и полей структур.
  - `TryResolveExprType` - **best-effort семантический** тип: литералы -> `"int"`, `!` -> `"int"`, `sizeof` -> `"ulong"`, `p + i` -> тип `p`. Имя используется для (а) проверки "это указатель?", (б) `sizeof`-fallback, (в) шага `++`/`+=` - поэтому точная ширина литерала важна только для `sizeof` (где у `NumberNode` своё правило `4`).
- `ExpressionGenerator.Arrays.cs` - `ArrayAccessNode` + `StoreR0ToArrayElement`.
- `ExpressionGenerator.Calls.cs` - `FunctionCallNode`/`IndirectCallNode` + call-site касты аргументов к типу параметра.
- `ExpressionGenerator.Cast.cs` - `GenerateCast`; приведение к указателю - no-op (`S64`), `(void)` вычисляет и выбрасывает.
- `ExpressionGenerator.Conditions.cs` - `GenerateCondition` (раскрытие `&&`/`||`, сравнения, сравнение с нулём).
- `ExpressionGenerator.Helpers.cs` - `SaveRegToStack`/`RestoreRegFromStack`; `ExpressionSaveDepth`, слот = `TotalLocalSize + ExpressionSaveDepth * 8`, адрес через `ADDR_SCRATCH_REG_EN = r27`. `IsSimpleOperand` включает `LabelAddressNode` (один `LDI`).
- `ExpressionGenerator.Increment.cs` - **`GenerateIncrement`** - `++`/`--` для `Identifier`/`ArrayAccess`/`Dereference`/`MemberAccess`. В начале - `const`-проверки. Шаг = 1 для скаляров и **`sizeof(pointee)`, когда значение lvalue само указатель** (`(*pp)++`, `pp[i]++`) - через `GetLValueStepBytes`/`GetIndexedElemStepBytes`. После шага и после load - `EmitCastToType`.
- `ExpressionGenerator.MemberAccess.cs` - `GenerateMemberAddress` + `.`/`->`; `(*p).x`, `(*pp)->x` (`DereferenceNode` разрешается через `TryInferStructTypeFromPointerExpr`).
- `ExpressionGenerator.Signedness.cs` - `IsExpressionSigned` (приведения к указателю беззнаковые).
- `ExpressionGenerator.Sizeof.cs` - `SizeofTypeNode`/`SizeofExprNode`; тип выражения выводится через резолвер указателей (`&`, касты, вызовы, `p + i`), struct-pointee - `StructLayout.Size`.
- `ExpressionGenerator.Unary.cs` - `GenerateUnaryOp` (для `-`, `!`, `~`).

**`StatementGenerator`** - `partial class` из 6 файлов + `StatementTypeResolver` (namespace `Nantuc.Compiler.C.CodeGenerator.Statement`, папка `Statement/`). Публичный API - `GenerateBlock(BlockNode)`; внутри распределено по partial'ам:
- `StatementGenerator.cs` - корень + switch по узлам, `_loopStack`; `LabelNode` -> `MarkLabel`, `GotoNode` -> `EmitJmp`, `ComputedGotoNode` -> вычисление цели в `Scratch0` + `JMP_IND`.
- `StatementGenerator.Assignments.cs` - `GenerateAssignment` (4 lvalue-ветки); **в начале вызывает `_exprGen.CheckConstTarget`**.
- `StatementGenerator.CompoundAssignments.cs` - `GenerateCompoundAssignment` -> `GenerateCompoundArrayElement` / `GenerateCompoundDeref` / `GenerateCompoundMember` / `GenerateCompoundIdent`; **overflow-касты на всех lvalue**; `+=`/`-=` масштабируют rvalue на `sizeof(pointee)`, когда значение lvalue - указатель (`*pp += 1`, `pp[i] += 1`).
- `StatementGenerator.ControlFlow.cs` - `GenerateIf`/`GenerateWhile`/`GenerateFor`/`GenerateDoWhile`/`GenerateReturn` (с `EmitCastToType` к типу возврата)/`GenerateBreak`/`GenerateContinue`.
- `StatementGenerator.Declarations.cs` - объявления локальных + инициализация.
- `StatementGenerator.InlineAsm.cs` - `InlineAsmNode` -> `new AssemblerParser().Assemble(...)`.
- `StatementTypeResolver.cs` - `IsArrayElemSigned`/`IsPointedSigned`/`IsFieldSigned` (вынесено из `StatementGenerator` для читаемости).

### Ассемблер

**`AssemblerBase`** (`Nantuc.Compiler.Asm.Base`) - абстракция эмиттера. Публичные свойства:
- `BaseAddress` - адрес для патча прыжков.
- `ErrorReporter` - публичное readonly-поле.
- `CodeSectionSize` / `DataSectionStart` / `DataSectionSize` - `{ get; protected set; }`, заполняются в `Build()`.

**`DirectAssembler`** (`Nantuc.Compiler.Asm`) - прямая запись в `MemoryStream`:
- `EmitInstruction(uint)` - 4 байта.
- `EmitInstruction64(uint, ulong)` - 4 + `Align8()` + 8.
- `EmitInstruction64WithLabel(uint, string)` / `EmitJump(uint, string)` - 4 + `Align8()` + placeholder, патч в `Build()`.
- `EmitJumpToAbsolute(uint, ulong)` - 4 + `Align8()` + 8, без патча.
- `EmitData(string, byte[])` - `Align8()`, `MarkLabel`, запись.
- `Build()` - фиксирует `DataSectionStart`/`DataSectionSize`/`CodeSectionSize`, патчит `_patches`.
- `Align8()` - `stackalloc byte[pad]` (0..7 байт).

**`AssemblerParser`** (`Nantuc.Compiler.Asm.Parser`) - `partial class` из 5 файлов (`AssemblerParser.cs` + `.Lexing.cs` + `.Instructions.cs` + `.DataSection.cs` + `.Numbers.cs`). Текстовый ассемблер. **Полный набор инструкций:**
- Без операндов: `NOP`, `END`, `RET`, `HALT`, `WAKE`.
- R-формат (2 регистра): `MOV`, `MOD`, `ADD`, `SUB`, `AND`, `OR`, `XOR`, `IN`, `OUT`, `SHR`, `SHL`, `DIV`, `MULT_INT`, `CMP`, `TEST`.
- U-формат (1 регистр): `JMP_IND`, `CALL_IND`, `WAKE_INT`, `INC`, `DEC`, `NOT`, `PUSH`, `POP`.
- **I+size-формат (1 регистр + `DataSize`): `CASTZ[.S8|.S16|.S32|.S64]`, `CASTS[...]`** - новый `FormatIWithSize`, эмитит `EmitInstI`.
- `LDI reg, const|label` - константа (`0x...` hex) или метка.
- `LOAD[.size] reg, addr` / `LOAD_UNSAFE ...`, `STORE[.size] reg, addr` / `STORE_UNSAFE ...`.
- `LOAD_IND[.size] regDst, regAddr` / `STORE_IND[.size] regSrc, regAddr` (+unsafe).
- `JMP`/`JZ`/`JNZ`/`JG`/`JL`/`CALL` - метка или абсолютный адрес.

**Разложение по partial'ам:**
- `AssemblerParser.cs` - поля (`_asm`, `_allowDataSection`, `_pendingData`, `_inDataSection`, `_pendingLabel`, `_currentLine`, `_opMap`, `_regMap`), конструктор, `Assemble(...)` (3 перегрузки), `Build(...)`, `PendingData` (record), `[GeneratedRegex]`-метод `GetRexExtensionAsm()`.
- `AssemblerParser.Lexing.cs` - `ProcessLines`, `StripComments`, `ProcessSectionDirective`, `ProcessDataLine`, `ProcessCodeLine`, `GetSectionDirective`, `NormalizeSizeExtension`, `FlushPendingData`.
- `AssemblerParser.Instructions.cs` - `ParseInstruction`, `SplitMnemonicAndSize`, `DispatchInstruction`, `FormatR`/`FormatU`/`FormatIWithSize`/`FormatLDI`/`FormatJumpType`/`FormatLOAD_STORE`/`FormatLOAD_IND_STORE_IND`, `RequireOperands`.
- `AssemblerParser.DataSection.cs` - `TryProcessDataDirective`, `TryAddIntegerData`, `TryAddStringData`, `AddPendingData`.
- `AssemblerParser.Numbers.cs` - `ParseReg`, `TryParseSize`, `TryParseLong`, `ParseNumber`, `IsNumber`.

**Нормализация размера:** `NormalizeSizeExtension` чинит `LOAD . S8` -> `LOAD.S8` через `GetRexExtensionAsm().Replace(instruction, "$1.$2")` (AOT-safe, `[GeneratedRegex]` на `(\w)\s*\.\s*(\w)`). Есть fast-path: если нет `' . '` или пробела вокруг `.` - возвращает строку без аллокаций.

**Состояние парсера - instance-level:** `_asm`, `_allowDataSection`, `_pendingData`, `_inDataSection`, `_pendingLabel`, `_currentLine`, `_opMap`, `_regMap` мутируются в `Assemble`. **Не потокобезопасен** . `_pendingData` накапливает `PendingData` и сбрасывается через `FlushPendingData()` в конце `Assemble` (или при переходе из `.data`/`.bss` обратно в `.text`).

**`AsmLanguageDefinition`** (`Nantuc.Compiler.Asm`) - `Mnemonics`/`Registers` (`FrozenSet`), regex'ы без `Compiled`. Использует `WordRegexBuilder`.

**`IRAssembler`** (`Nantuc.Compiler.Asm.IR.Emitеer`) - `partial class` из 3 файлов (`IRAssembler.cs` + `.Layout.cs` + `.Emit.cs`), список `AsmItem`:
- `IRAssembler.cs`:
  - `EmitInstruction64(uint, ulong)` валидирует `HasNeed64IntData(op)`.
  - `EmitJump(uint, string)` -> `AsmInstruction` с `TargetLabel`.
  - `EmitJumpToAbsolute(uint, ulong)` -> `AsmInstruction(..., isAbsolute: true)`.
  - `EmitData(string, byte[])` -> padding-`AsmData(alignment: 8)` + `MarkLabel` + `AsmData(data, alignment: 1)`. Пустой `AsmData` с `alignment: 8` - разделитель/выравнивание.
  - `MarkLabel` - дубли через `HashSet<string>`; при коллизии - `Asm_DuplicateLabel` с позицией существующей метки (ищется линейно).
  - `Build()` - двухпроходный: `labelAddresses = ComputeLabelAddresses()`, потом `EmitItem` для каждого элемента; `stackalloc byte[7]` padding для выравнивания.
  - `GetItems()` - **внутренний** `List<AsmItem>`, мутации видны `Build()`.
- `IRAssembler.Layout.cs` - **проход 1**: `ComputeLabelAddresses()` - `labels`, `DataSectionStart`, `DataSectionSize`, `CodeSectionSize`. `AdvanceInstructionOffset(instr, offset)` - единая offset-логика для инструкций; `Align(offset, alignment)` - extension на `ulong`.
- `IRAssembler.Emit.cs` - **проход 2**: `EmitItem`, `EmitInstructionItem` (4 байта кода, `PadTo(8)`, 8 байт данных для `HasImmediate`/`IsJump`), `EmitDataItem` (`PadTo(alignment)`, bytes), `PadTo` (использует `padding[..pad]`), `ResolveJumpTarget` (`Asm_UndefinedLabel` если нет метки).

> **Важно:** `ComputeLabelAddresses` (Layout) и `EmitItem` (Emit) обязаны считать `offset` **идентично**. Обе реализации опираются на общий `Align(...)` (`offset.AlignUp(alignment)`).

**`InstructionEncoder`** (`Nantuc.Compiler.Asm.Utils`) - кодирование 32-битного слова:
- `Encode`/`EncodeR`/`EncodeI`/`EncodeU`/`EncodeJ` - форматы.
- Специализированные: `EncodeLDI`/`EncodeLOAD`/`EncodeSTORE`/`EncodeLOAD_IND`/`EncodeSTORE_IND`/`EncodeCALL`/`EncodeRET`/`EncodeHALT`/`EncodeWAKE`/`EncodeEND`/`EncodeNOP`.
- **`Decode(uint)`** - покрывает все опкоды, включая `LOAD_UNSAFE`/`STORE_UNSAFE`/`LOAD_IND_UNSAFE`/`STORE_IND_UNSAFE`/`CMP`/`TEST`/`WAKE_INT`/`CASTZ`/`CASTS` (`CASTZ.S8 r0`, `CASTS.S32 r1`).
- Extension-блоки: `OpCode.ToUint()`/`AsText`, `RegType.ToUint()`/`AsText`, `OpCodeSize.ToUint()`/`AsText`.
- Extension-блок на `BinaryWriter`: `WriteInstruction(uint)`, `Align8()`, `WriteInstructionWithData64(uint, ulong)`. **В `DirectAssembler` не используется** (свои методы), но доступен для кастомных backend'ов.

**`AsmExtensions`** (`Nantuc.Compiler.Asm.Utils`) - extension-блок на `AssemblerBase`. Кодогенератор работает только через эти методы:
- R-формат: `EmitMov`, `EmitMult`, `EmitAdd`, `EmitSub`, `EmitMultInt`, `EmitDiv`, `EmitAnd`, `EmitOr`, `EmitXOr`, `EmitShl`, `EmitShr`, `EmitMod`, `EmitCmp`.
- U-формат: `EmitPush`, `EmitPop`, `EmitNot`, `EmitInc`, `EmitDec`.
- Специальные: `EmitLdi(ulong)`, `EmitLdi(string)`, `EmitLoadInd`, `EmitStoreInd`, `EmitLoad`, `EmitStore` (2 overload'а).
- Прыжки: `EmitJmp`, `EmitJz`, `EmitJnz`, `EmitJl`, `EmitJg`, `EmitCall`; `EmitInstJAbsolute`.
- Без операндов: `EmitEnd`, `EmitRet`, `EmitNop`, `EmitHalt`, `EmitWake`.
- Общие: `EmitInst`, `EmitInstU`, `EmitInstR`, **`EmitInstI`** (используется для `CASTZ`/`CASTS`), `EmitInstJ`, `EmitInstJAbsolute`, `EmitInstWithData`.

**`CodeGenUtils.EmitCastToType(reg, size, isSigned)`** (`Nantuc.Compiler.C.CodeGenerator`) - extension на `AssemblerBase`:
- `size == S64` -> no-op;
- `isSigned == true` -> `EmitInstI(OpCode.CASTS, reg, size)`;
- `isSigned == false` -> `EmitInstI(OpCode.CASTZ, reg, size)`.

### Оптимизации

**`AstOptimizer`** (`Nantuc.Compiler.C.Optimizations`) - `Add`/`Insert`/`Remove`/`RemoveAt`, `Count`, `GetType(i)`. `Optimize(program)` возвращает `IEnumerable<IReadOnlyLogOptimization>` - по одному на правило. Правил в этой партии нет.

**`IROptimizer`** (`Nantuc.Compiler.Asm.IR`) - `Optimize(items, maxPasses = 5)` - до неподвижной точки. Пропускает `AsmLabel`, применяет первое подходящее правило. `Clear()` на всех правилах в начале.

## Примеры для API

**Полный пайплайн:**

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

var tokens = new Lexer(source, ErrorReporter).Tokenize();
var program = new Parser(tokens, ErrorReporter).Parse();
new AstOptimizer().Optimize(program);

var structTable = StructLayout.Resolve(program.StructNodes, ErrorReporter);
var asm = new IRAssembler(baseAddress: 0x1000, ErrorReporter);
new FunctionGenerator(asm, structTable, ErrorReporter).Generate(program);

var items = asm.GetItems();
new IROptimizer().Optimize(items);

byte[] bytecode = asm.Build();
Console.WriteLine($"code: {asm.CodeSectionSize}, data: {asm.DataSectionSize} @ {asm.DataSectionStart}");
```

**Overflow узких типов:**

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
int main() { int a[3]; int x = (a[1] = 25) + 5; ... }     // пишет в a[1], не a[0]
```

**Указатели любой глубины:**

```c
int main() { int a[1] = { 77 }; int *p = a; int **pp = &p; return **pp; }      // 77
int main() { int a[1] = { 0 }; int *p = a; int **pp = &p; **pp = 42; return a[0]; }  // 42
int main() { int *v[2]; int **pp = v; return sizeof(*pp); }                     // 8
int main() { int *v[2]; int **pp = v; return sizeof(**pp); }                    // 4
int main() { int a[3] = {1,2,3}; int *p = a; int **pp = &p; (*pp)++; return **pp; }  // 2 - шаг sizeof(**pp) = 4
void set(int **pp) { **pp = 42; }                                               // out-параметр
void swap(int **a, int **b) { int *t = *a; *a = *b; *b = t; }
```

`++`/`--`/`+=`/`-=` для lvalue-указателя (`*pp`, `pp[i]`, элементы массива указателей) шагают на `sizeof(элемента)`, а не на 1 байт.

`struct S **pps; (*pps)->x = 1;` тоже работает (`*` любого уровня в member access). Поля-указатели в структурах (`struct node *next`) по-прежнему **не** поддерживаются - объявление поля принимает только простой тип.

**`const`:**

```c
const int LIMIT = 100;
int * const p = &a;              // p нельзя переприсвоить, *p можно
const int *q = &a;               // q можно, *q нельзя
const int arr[3] = { 1, 2, 3 };  // arr[i] нельзя

x = 6;              // - CodeGen_AssignmentToConst (1316)
x++;                // - CodeGen_IncrementOfConst  (1317)
(x = 6) + 1;        // - тоже - через GenerateAssignmentExpr
arr[0] = 10;        // -
*p = 10;            // - (если p = const int*)
p = &b;             // - (если p = int* const)
```

**Прямой ассемблер + Nanasm:**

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
        CASTS.S32 r1            ; знаковое расширение
        END
    """, baseAddress: 0x1000, ErrorReporter);
```

**Дизассемблирование:**

```csharp
InstructionEncoder.Decode(raw);   // "ADD r1, r2" / "CASTS.S32 r0" / "UNKNOWN" больше нет
```

## Приближенность модуля к пользователю

Средняя. Пользователь Nantuc C работает через `VmApplication.Compile(source)`, автор языка/расширений - здесь.

- Автор нового синтаксиса - `Lexer`/`Parser` (partials в `Parser/*.cs`)/`ASTNode` (`C/AST/`).
- Автор оптимизаций - `IAstOptimizationRule`/`IOptimizerIRRule`.
- Автор нового backend'а - `AssemblerBase`.
- Автор нового target'а ISA - `InstructionEncoder` + `AsmExtensions`.
- Автор Nanasm-скриптов - `AssemblerParser` с секциями `.data`/`.bss`/`.text`/`.code` (partials в `Asm/Parser/`).

**Что стоит делать:**
- `IRAssembler` для production-пайплайна; `DirectAssembler` - для тестов.
- Пользовательские оптимизации - через `Add` в `AstOptimizer`/`IROptimizer`; правила идемпотентны (`Clear()` на входе).
- Для inline-asm - `AsmLanguageDefinition.Mnemonics`/`Registers` как источник истины.
- **`const`** - использовать как гарантию неизменяемости в API и внутренних данных.
- **Overflow** - писать в узкие типы (byte/char/short/int/uint/ushort) как в обычном C; касты вставляет кодогенератор.
- `InstructionEncoder.Decode(uint)` - для отладки.
- **Добавление нового выражения** - новый partial `ExpressionGenerator.Xxx.cs` в `CodeGenerator/Expression/`; **нового оператора** - новый partial `StatementGenerator.Xxx.cs` в `CodeGenerator/Statement/`. API-методы не меняются, `Parser`/`StatementGenerator.cs` только диспетчеризуют.
- **Добавление новой директивы данных** - в `AssemblerParser.DataSection.cs` (один case в `TryProcessDataDirective`); **нового формата операндов** - в `AssemblerParser.Instructions.cs` (`Format*` + case в `DispatchInstruction`).

**Что не стоит делать:**
- Полагаться на `FunctionNode.Body` у `extern` - там `null!`.
- Полагаться на `RegisterAllocator` для >22 одновременно живых скаляров.
- `.data` в inline-asm - запрещено.
- `const` на полях `struct` - не поддержано.
- Один `AssemblerParser` на несколько потоков - не потокобезопасен.
- **Полагаться на compile-time свёртку `const`** - его нет; `const int N = 10; int arr[N];` - ошибка парсинга.

## Особенная информация

### Метки, `goto` и computed goto

В Nantuc C добавлены:

- `name:` - именованная метка;
- `goto name;` - прямой переход;
- `&&name` - адрес метки как значение типа `void*` (GNU C *labels as values*);
- `goto *expr;` - вычисляемый переход по адресу, который вернул `expr`.

Пример диспетчера:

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

**Правила и область видимости.**

1. Метка принадлежит функции, а не блоку. Вложенные `{}` не создают новую область видимости меток: все метки функции образуют одно пространство имён. Повторное определение в той же функции - `CodeGen_DuplicateLabel`; одинаковые имена в разных функциях разрешены.
2. Имена меток отделены от переменных и функций (как в C). Например, `int x; goto x; x: return x;` корректен: `goto` и `x:` работают с меткой, `return x` - с переменной.
3. `goto name` и `&&name` должны ссылаться на метку **этой же** функции, иначе компилятор выдаёт `CodeGen_UndefinedLabel`. Переход в вложенный блок или из него разрешён, как в C. `break`/`continue` по-прежнему относятся только к лексически объемлющему циклу.
4. `goto *expr` статически цель не проверяет. В корректной программе `expr` - адрес метки этой же функции, полученный через `&&label` (его можно копировать через указатели, массивы и передавать в вызовы). Переход по адресу метки другой функции, по адресу после возврата из функции, по произвольному числу или `0` - неопределённое поведение. VM проверяет только, что адрес меньше размера ОЗУ; проверки принадлежности метки активному вызову нет.
5. Адрес метки - это адрес кода, а не безопасная ссылка на кадр функции. После `RET` адрес остаётся числом, но `rSP`, локальные смещения, сохранённые регистры и адрес возврата уже относятся к другому вызову. Поэтому **глобальных меток нет**: прыжок в тело уже вернувшейся функции не восстановит её кадр и почти наверняка повредит стек/регистры. Если нужно межфункциональное состояние, используйте явный `state` + `switch`/`while`, хвостовые вызовы или отдельный механизм продолжений (continuations), а не `goto`.

**Как это устроено в компиляторе.**

- `Parser.Statements.cs` разбирает `label:`, `goto name;`, `goto *expr;`; `Parser.Expressions.cs` в `ParseUnary` распознаёт `&&label` как `LabelAddressNode`. В обычной бинарной позиции `&&` остаётся логическим И.
- AST: `LabelNode(Name)`, `GotoNode(Target)`, `ComputedGotoNode(Target)`, `LabelAddressNode(Label)`.
- `FunctionLabelCollector` обходит функцию, проверяет дубликаты и неизвестные ссылки, а также назначает каждой метке уникальное ассемблерное имя (`L<n>`). Поэтому одинаковые метки разных функций не сливаются в одной секции кода.
- Кодогенерация: `label:` -> `MarkLabel(L<n>)`; `goto name` -> `JMP L<n>`; `&&name` -> `LDI reg, L<n>`; `goto *expr` -> вычисление `expr` в scratch-регистр + `JMP_IND reg`.
- `CfgBuilder` добавляет ребро из блока `goto` в блок метки, а для computed goto - рёбра во все метки этой функции, чей адрес берётся через `&&`. Это позволяет liveness и раскраске регистров корректно учитывать переходы в обход структурированных конструкций, в том числе несводимые графы.
- Ограничение анализа: цель `goto *expr` моделируется как множество меток, адрес которых взят в этой функции. Получение адреса другой метки арифметикой над `&&label` или передача адреса между функциями выходят за пределы модели; для таких низкоуровневых трюков остаётся `asm`.

**Варианты реализации меток - сравнение.**

| Вариант | Плюсы | Минусы и когда выбирать |
|---|---|---|
| **C/GNU-стиль: метки функции + `goto`/`goto *expr`** (реализовано) | Привычная семантика C, работает выход из вложенных циклов, есть совместимый синтаксис GNU для таблиц переходов; минимальные изменения frontend | Метка видна всей функции, а не только блоку; нет статической защиты от `goto *` по чужому/устаревшему адресу. Хороший базовый вариант для C-подобного языка |
| **Блочные метки** (метка видна только в своём блоке и вложенных блоках; переход внутрь/наружу запрещён или ограничен) | Проще статически проверять структуру, меньше «спагетти-кода»; легче оптимизировать | Не совпадает с C: нельзя выйти из вложенного цикла одним `goto`; сложнее правила видимости и диагностики; computed goto всё равно требует проверки активности кадра |
| **Явные метки-значения / непрозрачные handle** (`label_t`, отдельный тип, возможно с id функции и поколением активации; `goto` проверяет handle в VM) | Безопаснее: нельзя подделать адрес, можно запретить переход после возврата; удобно для sandbox/VM | Нужны новый тип/операции VM, проверки во время выполнения, изменение ABI и, возможно, Calling Convention; тяжелее и медленнее, чем адрес метки. Имеет смысл как отдельный безопасный механизм, а не как обычный C-совместимый `goto` |
| **Глобальные метки / продолжения** (глобальная таблица меток, переход между функциями) | Формально позволяет реализовать корутины/машины состояний вручную | Для обычного `goto` небезопасно: нужно сохранять/восстанавливать кадр (или реализовать полноценные continuations/активационные записи). Без этого переход в чужую/завершённую функцию ломает `rSP`, локальные переменные и возврат. Не рекомендуется как расширение обычного C |

Рекомендация для Nantuc C: оставить **C/GNU-стиль с областью видимости функции** как основной вариант. Глобальные метки не добавлять; если понадобится безопасный межфункциональный переход, проектировать его отдельно как continuation/handle с проверкой активации, а не как расширение `goto`.

### Каталог AST-узлов

Все узлы в **`Nantuc.Compiler.C.AST`**, файлы в `C/AST/` (34 класса узлов; `InlineAsmOperand` и `StructField` - вспомогательные типы в той же папке/файле). Базовый `ASTNode` - только `NameNode`. `Parser.Parse()` возвращает `ProgramNode`.

**Корневые / декларации**

| Узел | Что содержит | Где создаётся |
|---|---|---|
| `ProgramNode` | `GlobalVarNodes`, `FunctionNodes`, `StructNodes`, `IncludesList` | `Parser.TopLevel.cs` -> `Parse()` |
| `StructDeclNode` | `Name`, `Fields: List<(type, name)>` | `Parser.TopLevel.cs`, ветка `struct Name { ... }` |
| `FunctionNode` | `Name`, `ReturnType`, `Parameters`, `Body`, `IsExternal`, `LocalSize`, **`ReturnIsPointer`** | `Parser.Declarations.cs` -> `ParseFunction`, `Parser.TopLevel.cs` -> `extern`-ветка |
| `ParameterNode` | `Type`, `Name`, `IsPointer`, `PointedType`, `IsConst`, `IsPointedConst` | `Parser.Declarations.cs` -> `ParseFunction` |
| `VariableNode` | `Type`, `Name`, `Initializer`, `ArrayInitializer`, `IsArray`, `ArraySize`, `IsPointer`, `PointedType`, `StructTypeName`, `IsConst`, `IsPointedConst` | `Parser.Declarations.cs` -> `ParseVariableTail` |

**Операторы / statements**

| Узел | Что содержит | Где создаётся |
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
| `InlineAsmNode` | `AsmCode: string` | `Parser.Statements.cs` -> `ParseInlineAsm` |

**Выражения**

| Узел | Что содержит | Где создаётся |
|---|---|---|
| `NumberNode` | `Value: long` | `Parser.Expressions.cs` -> `ParseNumberAtom` (из `ParsePrimary`) |
| `StringLiteralNode` | `Text: string` (escape раскрыты), `Length` | `Parser.Expressions.cs` -> `ParseStringAtom` (из `ParsePrimary`) |
| `CastNode` | `TypeName`, `PointerLevel`, `IsPointer` (`=> PointerLevel > 0`), `Operand` | `Parser.Expressions.cs` -> `ParseCast` |
| `IdentifierNode` | `Name` | `Parser.Expressions.cs` -> `ParseIdentifierAtom` |
| `AssignmentNode` | `Name`, `IndexExpr?`, `LValue`, `CompoundOp?`, `Value` | `Parser.Expressions.cs` -> `ParseAssignment` |
| `BinaryOpNode` | `Operator`, `Left`, `Right` | `Parser.Expressions.cs` -> `ParseLogicalOr`/`And`, `ParseBitwiseOr`/`Xor`/`And`, `ParseEquality`, `ParseRelational`, `ParseShift`, `ParseAdditive`, `ParseMultiplicative`, `ParseComma` |
| `UnaryOpNode` | `Operator`, `Operand` | `Parser.Expressions.cs` -> `ParseUnary` |
| `IncrementNode` | `Target`, `Delta`, `IsPrefix` | `Parser.Expressions.cs` -> `ParseUnary` (префикс), `ParsePrimary` (постфикс) |
| `FunctionCallNode` | `Name`, `Arguments` | `Parser.Expressions.cs` -> `ParseIdentifierAtom` |
| `IndirectCallNode` | `Callee`, `Arguments` | `Parser.Expressions.cs` -> `ParsePostfixIndirectCall` |
| `ArrayAccessNode` | `ArrayName`, `Index` | `Parser.Expressions.cs` -> `ParseIdentifierAtom` |
| `AddressOfNode` / `DereferenceNode` | `Operand` | `Parser.Expressions.cs` -> `ParseUnary` |
| `LabelAddressNode` | `Label` (`&&name` -> адрес метки) | `Parser.Expressions.cs` -> `ParseUnary` |
| `MemberAccessNode` | `Object`, `FieldName`, `IsArrow` | `Parser.Expressions.cs` -> `ParsePostfixMemberAndIncrement` |
| `SizeofTypeNode` / `SizeofExprNode` | `TypeName`/`PointerLevel`, `Operand` | `Parser.Expressions.cs` -> `ParseUnary` |

Итого 34 наследника. **Кто ходит по AST в кодогенераторе:** `ExpressionGenerator` (все partial'ы), `StatementGenerator` (все partial'ы + `StatementTypeResolver`), `SaveDepthEstimator`, `RegisterAllocator` (`CfgBuilder` - def/use, inline asm, рёбра goto/computed goto, `VariableAccessAnalyzer.CollectAddressTakenVars`), `LocalVarCollector.Collect`, `FunctionLabelCollector.Collect`, `ConstantEvaluator`, `FunctionAbiTable.Visit`, `InlineAsmAnalysis.Visit`. При добавлении узла - обновите все эти места.

### Переполнение узких целых типов

Кодогенератор эмитит `CASTZ`/`CASTS` (опкоды 43/44) после записи в переменную/регистр/поле/элемент массива/return - чтобы значение в регистре всегда было в канонической форме своего типа.

**Канонические формы:**

| Тип | `OpCodeSize` | Signed | Диапазон |
|---|---|---|---|
| `byte` | S8 | нет | `0..255` (верхние 56 бит - нули) |
| `char` | **S16** | да | `−32768..32767`, sign-extended |
| `short` | S16 | да | `−32768..32767` |
| `ushort` | S16 | нет | `0..65535` |
| `int` | S32 | да | `−2³¹..2³¹−1`, sign-extended |
| `uint` | S32 | нет | `0..2³²−1` |
| `long` | S64 | да | как есть |
| `ulong` | S64 | нет | как есть |

> **`char` в Nantuc C - 16-битный знаковый (`S16`)**, не 8-битный как в стандартном C. Следствия: `sizeof(char) == 2`; `char c = 120; c += 100;` -> `220` (влезает в int16); `char c = 32767; c += 1;` -> `−32768` (обёртка).

**Где вставляются касты (`Nantuc.Compiler.C.CodeGenerator`, по partial'ам):**

| Событие | Каст | Partial |
|---|---|---|
| `LOAD[.size]` из памяти | `LOAD` zero-extends -> **`CASTS.S<size>`** для signed-типов | `VariableAccessor` |
| `STORE[.size]` в память | `STORE` сам усекает - каст не нужен | `VariableAccessor` |
| `x = value`, `x op= value`, `x++` (register) | после операции - `CASTZ`/`CASTS` в home-регистре | `VariableAccessor`, `Assignment.cs`, `Increment.cs`, `CompoundAssignments.cs` |
| `(x = value)`, `(x op= value)`, `x++` в выражении | после операции - `CASTZ`/`CASTS` в `targetReg` | `Assignment.cs`, `Increment.cs` |
| `arr[i] = value`, `*p = value`, `obj.f = value` | после load и после операции - `CASTZ`/`CASTS` | `Arrays.cs`, `MemberAccess.cs`, `CompoundAssignments.cs` |
| `arr[i]++`, `(*p)++`, `(obj.f)++` | после load и после `INC`/`DEC` - `CASTZ`/`CASTS` | `Increment.cs` |
| Call-site (аргумент -> `r0..r3`) | `CASTZ`/`CASTS` к типу параметра | `Calls.cs`, `FunctionGenerator` |
| Prologue (параметр 4+ из pseudo-global) | после `LOAD` - `CASTZ`/`CASTS` | `FunctionGenerator` |
| `RETURN` (значение в `r0`) | перед `JMP epilogue` / `END` - `CASTZ`/`CASTS` к типу возврата (non-pointer scalar) | `ControlFlow.cs` (`GenerateReturn`) |

**Что НЕ кастуется:**
- Промежуточный результат арифметики - C-семантика: `byte + byte` даёт `int`; усечение только на следующей записи.
- `long`/`ulong` - `S64`, `EmitCastToType` no-op.
- Указатели и структуры.

**Реализация:**
- `CodeGenUtils.IsSignedType(type)` - `char/short/int/long` -> `true`.
- `CodeGenUtils.EmitCastToType(reg, size, isSigned)` - extension на `AssemblerBase`.
- `VarLocation.IsSigned` / `GlobalInfo.IsSigned` - вычисляются в `VariableLayoutBuilder.Build` / `GlobalMemoryManager.Allocate`.
- `VariableAccessor.LoadToRegister` - `CASTS` после `LOAD`; `StoreFromRegister` - каст home-регистра.

### Константность (`const`) - семантика и ограничения

`const` в Nantuc C - **compile-time гарантия неизменяемости** (не .rodata, не constant folding). Значение хранится обычным образом; запрет на запись диагностируется на этапе кодогенерации.

**Поддерживаемые формы**

| Декларация | Что запрещено | Поля `VariableNode` |
|---|---|---|
| `const int x` | `x = ...; x++; x += ...;` | `IsConst = true` |
| `int * const p` | `p = ...; p++; p += ...;` (можно `*p = ...`) | `IsConst = true`, `IsPointedConst = false` |
| `const int *p` | `*p = ...; (*p)++; p[i] = ...` (можно `p = ...`) | `IsConst = false`, `IsPointedConst = true` |
| `const int * const p` | и то, и другое | оба `true` |
| `const int arr[N]` | `arr[i] = ...; arr[i]++` | `IsPointedConst = true`, `IsConst = false` |
| `void f(const int x)` | `x = ...` | `ParameterNode.IsConst = true` |
| `void f(const int *p)` | `*p = ...` | `ParameterNode.IsPointedConst = true` |

**Синтаксис:** `Parser.Declarations.cs` -> `ParseDeclSpec` -> `(type, pointerLevel, prefixConst, ptrConst)`; `[const] type`, `type const`, затем любое число `*` (каждый может сопровождаться `const`). `DeclaratorShape(type, level)` собирает `IsPointer`/`PointedType` (`int **p` -> `"int*"`). Тот же цикл звёзд в `ParseCast`/`ParseSizeofTypeInParens` через `ParsePointerStars`.

**Проверки в кодогенераторе:**
- `ExpressionGenerator.CheckConstTarget(assign)` - **internal, единая точка** (в `ExpressionGenerator.Assignment.cs`); вызывается из `GenerateAssignmentExpr` (expression-context) и из `StatementGenerator.GenerateAssignment` (`StatementGenerator.Assignments.cs`, statement-context).
  - `assign.IndexExpr != null` -> `IsPointedConst(name)`;
  - `assign.LValue is DereferenceNode` -> `IsPointedConst(ptrName)`;
  - `assign.LValue is MemberAccessNode` -> `var (_, field, _) = ResolveMemberAccessType(member); if (field.IsConst)`
  - простое имя -> `IsConst(name)`.
- `ExpressionGenerator.GenerateIncrement` (`ExpressionGenerator.Increment.cs`) - `IsConst`/`IsPointedConst` для `Identifier`/`ArrayAccess`/`Dereference`.

**Новые `ErrorCode`:**
```csharp
CodeGen_AssignmentToConst = 1316,   // "Cannot assign to const '{0}'"
CodeGen_IncrementOfConst  = 1317,   // "Cannot increment/decrement const '{0}'"
```

**Не поддерживается:**
1. `const` на полях `struct` - `CheckConstTarget` для `MemberAccessNode` делает `return` (TODO).
2. `const` на call-site - `const int*` -> `int*` не диагностируется.
3. Constant folding - `const int N; int arr[N];` - ошибка парсинга.
4. `const` в `extern`-объявлениях.
5. `&x` от `const x` даёт обычный `int*`.

**С регистрами:** `RegisterAllocator` не исключает `const` из кандидатов - запись блокируется на уровне кодогенерации, до инструкции `Store`/`Inc`/`Dec` не доходит. `&x` - `CollectAddressTakenVars` гарантирует, что такие переменные живут в памяти.

### Строковые литералы (`"..."`)

`"..."` в позиции выражения - **адрес статического `char[]` в секции данных**, а не набор числовых инициализаторов. Для этого заведён отдельный узел `StringLiteralNode`, поэтому литерал можно передать в функцию, вернуть из функции и присвоить указателю:

```c
int len(char *s) { int i = 0; while (s[i] != 0) i = i + 1; return i; }

int main() {
    print("hi");                 // то, что раньше падало в парсере
    char *p = "hi";              // локальный указатель
    return len("hello");         // 5
}

char *msg = "hi";                // глобальный указатель
char *greet() { return "hi"; }   // и вернуть из функции (адрес статический - висячего указателя нет)
```

**Как устроено:**

| Шаг | Где | Что делает |
|---|---|---|
| Лексер | `Lexer.Literals.cs` -> `ReadString` | `TokenType.String` с сырым текстом вместе с кавычками |
| Парсер | `Parser.Literals.cs` -> `ParseStringText` | раскрывает `\n \t \r \0 \\ \' \" \xNN`, остальные символы оставляет как есть; результат - `string` |
| Парсер | `Parser.Expressions.cs` -> `ParseStringAtom` | `StringLiteralNode(text)` из `ParsePrimaryAtom` |
| Кодоген | `StringLiteralPool.GetLabel` | литерал -> метка `__str_N` в `.data`; одинаковые литералы интернируются (один адрес на все вхождения) |
| Кодоген | `ExpressionGenerator` | `StringLiteralNode` -> `LDI reg, "__str_N"` (адрес), плюс правила в `Sizeof.cs`/`Signedness.cs`/`PointerOps.cs` (`char*`) |
| Кодоген | `FunctionGenerator.DataSection` | после генерации тел функций - `EmitData("__str_N", data)` |

Данные эмитятся лениво: в `.data` попадают только литералы, до которых дошла кодогенерация.

**Формат данных:** элемент строки - `char`, а `char` в Nantuc C занимает 2 байта (`S16`, см. раздел «Переполнение узких целых типов»), поэтому строка пишется как **UTF-16LE** + 16-битный NUL и дополняется до 8 байт: `"hi"` -> `68 00 69 00 00 00 00 00`. Это ровно то, что ожидает `print` из `print.nc` (порт `PortCharEncoding.Utf16`: 2 записи = 1 символ). `sizeof("abc") == (3 + 1) * 2 == 8`.

**Ограничения и следствия:**

1. **Литералы мутабельны.** В ВМ нет read-only сегмента, `.data` - обычная RAM, поэтому `char *p = "hi"; p[0] = 'H';` собирается и выполняется (для C это UB, здесь - просто запись в `.data`). `const` в Nantuc C - compile-time гарантия, а не защита памяти.
2. **Нет постфиксной индексации произвольных выражений** - `"hi"[0]` не разберётся (в парсере индексация есть только у `<identifier>[i]`). Используйте `char *p = "hi"; p[0]`.
3. **Нет склейки соседних литералов** (`"a" "b"`) и интерполяции.
4. **Нет проверки типов на call-site.** `print("hi")` собирается, но `f("hi")` для `int`-параметра тоже соберётся (адрес усечётся до `int`) - семантического анализа в компиляторе нет вообще, типы проверяются только в тех местах кодогенератора, где без них нельзя.
5. Адрес литерала разрешается ассемблером при `Build()` (как `func_*`), поэтому корректен при любом `BaseAddress`.

**Связанные архитектурные ограничения (не только про строки):** нет отдельного семантического прохода (парсер + кодогенератор слиты, типы выражений выводятся ad-hoc в `TryResolveExprType`/`IsExpressionSigned`); нет таблицы символов на уровне AST (`GlobalMemoryManager` создаётся кодогенератором); литерал - единственный вид выражения, чьё значение - адрес статики, и он требует ручного обхода всех switch'ей по `ASTNode` (при добавлении нового узла обновите `ExpressionGenerator`, `CfgBuilder`, `VariableAccessAnalyzer`, `LocalVarCollector`, `SaveDepthEstimator`, `ConstantEvaluator`).

### WAsm / кроссплатформенность

| Аспект | Статус | Комментарий |
|---|---|---|
| Сборка в WAsm | - | Нет `unsafe`, `DllImport`, `LibraryImport`. `stackalloc` только в `DirectAssembler.Align8` и `IRAssembler.Build` (0–7 байт). |
| `NativeMemory` | - | Не используется. |
| `stackalloc` / `InlineArray` | - | `stackalloc byte[pad]` (0..7 байт) в `DirectAssembler.Align8`; `stackalloc byte[7]` в `IRAssembler.Build`. |
| `Interlocked` / `Volatile` | - | Не используются. |
| `System.Collections.Frozen` | - | `FrozenSet` + **`FrozenDictionary`** (`_regMap`/`_opMap`). |
| `[GeneratedRegex]` | - | `AssemblerParser.GetRexExtensionAsm()` - единственный regex в горячем пути. |
| `Regex` без `Compiled` | - | `AsmLanguageDefinition._mnemonicsRegex`/`regex`, `WordRegexBuilder.Build` - без `Compiled`. |
| `Enum.ToString()` | !!️ | **Убран из диагностики** - заменён на `TokenTypeExtension.AsText` / `OpCode.AsText`. |
| `DiagnosticData` | - | Готовая строка при создании, без боксинга и рефлексии. |
| `switch` по `OpCode`/`TokenType` | - | Jump-table, AOT-friendly. |

**Итог:** собирается под WAsm и AOT, если убрать `RegexOptions.Compiled`.

### Пайплайн компиляции

```
source (Nantuc C)
  │
  ▼
Lexer.Tokenize() -> List<Token>                  // <<=, >>= - 3-символьные
  │
  ▼
Parser.Parse() -> ProgramNode                     // C.AST; 34 узла
  │  (ParseDeclSpec: [const] Type [* [* ...]]; ParseFunction: isReturnPointer)
  │  (partials: Parser.cs / .TopLevel.cs / .Declarations.cs /
  │             .Expressions.cs / .Statements.cs / .Literals.cs)
  │
  ├── StructLayout.Resolve(program.StructNodes)
  │
  ▼
FunctionGenerator.Generate(program)               // C.CodeGenerator.FunctionGen
  ├── GlobalMemoryManager.Allocate(...) - IsSigned вычисляется
  ├── GenerateGlobalInit (только скаляры)
  ├── EmitJmp("func_main")
  ├── foreach func in FunctionNodes:
  │     ├── LocalVarCollector.Collect(func.Body)
  │     ├── FunctionContext.Create(...) -> VarMap + IsSigned + ReturnSize/ReturnIsSigned
  │     ├── RegisterAllocator.AllocateRegisters(...) - &var -> стек
  │     ├── пролог: push savedRegs, sub rSP, stackAlloc, params -> registers
  │     ├── StatementGenerator.GenerateBlock(func.Body)
  │     │   (partials: StatementGenerator.cs / .Assignments.cs /
  │     │             .CompoundAssignments.cs / .ControlFlow.cs /
  │     │             .Declarations.cs / .InlineAsm.cs)
  │     └── эпилог: add rSP, pop savedRegs, ret / END для main
  └── EmitData для глобалов, строковых литералов и pseudo-globals
  │
  ▼
AssemblerBase (DirectAssembler | IRAssembler)
  │  Assembles при Build():
  │  - IRAssembler: проход 1 (ComputeLabelAddresses) -> проход 2 (EmitItem)
  │  - DirectAssembler:   прямая запись + патч _patches
  │  - DataSectionStart / DataSectionSize / CodeSectionSize
  │
  ▼
byte[] (32-битные слова ISA + 8-выровненные данные)
```

### Формат инструкции и `InstructionEncoder`

32-битное слово ISA:

```
Bits  0-7   : OpCode         (8 бит, до 256 опкодов)
Bits  8-12  : Reg1           (5 бит, целевой/основной регистр)
Bits 13-17  : Reg2           (5 бит, второй регистр-источник)
Bits 18-19  : OpCodeSize     (2 бита: 0=S8, 1=S16, 2=S32, 3=S64)
Bits 20-31  : не используется
```

**Форматы:**

| Формат | Метод | Примеры | Операнды |
|---|---|---|---|
| R | `EncodeR(op, regDst, regSrc)` | `MOV`, `ADD`, `SUB`, `AND`, `OR`, `XOR`, `MUL`, `DIV`, `MOD`, `SHL`, `SHR`, `CMP`, `TEST`, `IN`, `OUT` | 2 регистра |
| R+size | `Encode(op, regDst, regSrc, size)` | `LOAD_IND`, `STORE_IND` (+unsafe) | 2 регистра + размер |
| I | `EncodeI(op, reg, size)` | `LDI`, `LOAD`, `STORE` (+unsafe), **`CASTZ`, `CASTS`** | 1 регистр + размер (+64-битный immediate после выравнивания для LDI/LOAD/STORE) |
| U | `EncodeU(op, reg)` | `INC`, `DEC`, `NOT`, `PUSH`, `POP`, `CALL_IND`, `JMP_IND`, `WAKE_INT` | 1 регистр |
| J | `EncodeJ(op)` | `JMP`, `JZ`, `JNZ`, `JG`, `JL`, `CALL` | 64-битный адрес после выравнивания |
| - | `EncodeEND/NOP/RET/HALT/WAKE` | - | без операндов |

**64-битные операнды:** после инструкции - `Align8()`, затем 8 байт little-endian.

**`Decode(uint)`** - обратное разложение (для отладки):
```csharp
InstructionEncoder.Decode(raw);   // "ADD r1, r2" / "LOAD.S32 r0, [data64]" / "CASTS.S16 r5"
```

### Ассемблер Nanasm: секции данных

**Директивы секций**

| Директива | Действие |
|---|---|
| `.data`, `.bss`, `.section .data`, `.section .bss` | открыть секцию данных |
| `.text`, `.code`, `.section .text`, `.section .code` | закрыть секцию данных |

`.bss` семантически совпадает с `.data`.

**Директивы данных** (только внутри `.data`/`.bss`)

| Директива | Алиас | Ширина | Пример | Результат |
|---|---|---|---|---|
| `.byte` | `db` | 1 | `.byte 1, 2, 3` | `[01 02 03]` |
| `.byte` | - | 1 | `.byte "abc"` | `[61 62 63]` |
| `.word` | `dw` | 2 | `.word 0x1234` | `[34 12]` |
| `.dword` | `dd` | 4 | `.dword 0xDEADBEEF` | `[EF BE DE DE]` |
| `.quad` | `dq` | 8 | `.quad 0x...` | 8 байт little-endian |
| `.ascii` | - | 1 | `.ascii "Hi"` | `[48 69]` |
| `.asciz` | `.string` | 1 (+NUL) | `.asciz "Hi"` | `[48 69 00]` |
| `.zero` | `.space` | N | `.zero 256` | 256 нулевых байт |

**Ограничения**

| Ограничение | Причина | Что делать |
|---|---|---|
| `.data` запрещён в inline-asm | `allowDataSection: false` | Вынесите `.data` в Nanasm-файл |
| `.quad <label>` не поддержан | Нет патча меток в `EmitData` | `.quad 0` + инициализация в `__global_init` |
| `.align N` не поддержан | `EmitData` всегда выравнивает на 8 | Полагайтесь на авто-8 |
| `;` в строке обрезается | `Split(['\n', ';'])` в `ProcessLines` | Не используйте `;` в `.ascii`/`.asciz` |
| Только little-endian | Платформа Nantuc | - |

### Диагностика: `DiagnosticData` и AOT

Аргументы диагностики - `ReadOnlySpan<DiagnosticData>` (не `object[]`):

```csharp
public readonly record struct DiagnosticData
{
    public string Text { get; }
}
```

Что это даёт для AOT:
- Нет боксинга `int`/`char`/enum.
- Нет виртуального `Object.ToString()` - строка уже готова.
- `Enum.ToString()` в диагностике убран (`TokenTypeExtension.AsText` / `OpCode.AsText`).
- `Type.Name` в диагностику не передаётся.

**Итог:** `DiagnosticData` полностью AOT-safe.

### `DirectAssembler` vs `IRAssembler`

| | `DirectAssembler` | `IRAssembler` |
|---|---|---|
| Хранение | `MemoryStream` + `BinaryWriter` | `List<AsmItem>` |
| Патч меток | `_patches` в `Build()` | `labelAddresses` в первом проходе (`ComputeLabelAddresses`) |
| IR | - | + |
| Проверка `HasNeed64IntData` | - (только при `EmitInstruction64`, `EmitInstruction64WithLabel`) | - при `EmitInstruction64` (тоже не при `EmitInstruction64WithLabel`) |
| Валидация дублей меток | + | + |
| Двухпроходный Build | - | + (`Layout` -> `Emit`) |
| `.data` через `AssemblerParser` | + | + |
| `EmitData` | `Align8()` + `MarkLabel` + bytes | padding-`AsmData(alignment: 8)` + `MarkLabel` + `AsmData(data, alignment: 1)` |
| Padding-буфер | `stackalloc byte[pad]` (0..7) per call | вычисляется автоматически `stackalloc byte[PaddingChunkSize]` -> `writer.Write(zeros[..chunk]` |
| `GetItems()` мутируемый | - | + (внутренний `List<AsmItem>`) |

## Что исправить

### XML

1. **[XML] AST-иерархия - без `///`.**
    Включая `VariableNode.IsConst`/`IsPointedConst`, `ParameterNode.IsConst`/`IsPointedConst`, `FunctionNode.ReturnIsPointer`.

2. **[XML] `Parser` (все 6 partial'ов) и `ExpressionGenerator`/`StatementGenerator` (все partial'ы) - без `///`.**
    Особенно `CheckConstTarget` (`ExpressionGenerator.Assignment.cs`), `GenerateIncrement` (`ExpressionGenerator.Increment.cs`), `GenerateAssignmentExpr` (`ExpressionGenerator.Assignment.cs`). Split на partial'ы сделан именно для читаемости - логичное место добавить `///` в шапку каждого partial'а.

3. **[XML] `CodeGenUtils` - без `///`.**
    `IsSignedType`, `EmitCastToType`, `GetAlignment(type, structTable)` (жёсткое `8` для структур).

4. **[XML] `AssemblerParser` - шапка класса не перечисляет `.data`, `allowDataSection`, `CASTZ`/`CASTS`.**
    Файл: `Asm/Parser/AssemblerParser.cs`. Шапка класса упоминает только базовые форматы; partial'ы `.Lexing.cs`/`.Instructions.cs`/`.DataSection.cs`/`.Numbers.cs` вообще без `///`.
