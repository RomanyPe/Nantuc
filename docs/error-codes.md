# Compiler Error Codes

> Reference for `ErrorCode` (`Nantuc.Kernel.Diagnostics`).
> Numeric values are a **stable contract**: they appear in logs, telemetry,
> JSON, and tests. Existing values must not be changed; new ones may only be
> added at the end of their hundred.
>
> `[← Root](../README.md), [Kernel.Diagnostics](../../src/Nantuc.Kernel.Diagnostics/README.md)`

## Table of contents

- [Conventions](#conventions)
- [Ranges](#ranges)
- [General codes (1000–1099)](#general-codes-10001099)
- [Lexer (1100–1199)](#lexer-11001199)
- [Parser (1200–1299)](#parser-12001299)
- [Code generator (1300–1399)](#code-generator-13001399)
- [DirectAssembler (1400–1499)](#assembler-14001499)
- [How to add a new code](#how-to-add-a-new-code)
- [How to override text](#how-to-override-text)
- [Examples](#examples)

## Conventions

1. **Numbers are stable.** `NumericCode` from `CodeException` is part of the contract.
   Once a code has shipped in a release, its number must never be changed.
2. **One code - one template.** Every `ErrorCode` must have an entry
   in `DefaultErrorMessageProvider.templates`. This invariant is checked by the test
   `DefaultTemplates_HasEntryForEveryDefinedCode`.
3. **Placeholders - `string.Format`.** The template receives `{0}`, `{1}`, ... from
   `DiagnosticData`. The number of placeholders must match the number of arguments
   at the call site; the compiler does not check this.
3. **Placeholders - `string.Format`.** The template receives `{0}`, `{1}`, ... from
   `DiagnosticData`. The number of placeholders must match the number of arguments
   at the call site; the compiler does not check this.
4. **File prefix for lexer/parser codes.** Templates in the `Lexer_*` (1100–1102)
   and `Parser_*` (1200–1217, кроме include-кодов 1208/1209) ranges start with
   `{0}` = source file name. This lets the tooling show
   `main.nc: expected ';', got '}' at 10:5` without parsing the message text.
   `Lexer` gets the file name через `Lexer._fileName`, `Parser` — через
   `Parser._fileName`; оба пробрасываются из `ProjectBuilder.ParseCFile`.
5. **Localization** - via `IErrorMessageProvider` (see
   [How to override text](#how-to-override-text)). The built-in set is
   English only.
6. **Source locations.** `CodeException.SourceSpan` carries the source range
   (`FileName`, start/end line and column, offset and length) when it is known.
   The C parser fills `ASTNode.SourceSpan`, the assembler fills
   `AsmItem.SourceSpan`, and code generation/assembly errors propagate the
   active span through `ErrorReporter.CurrentSourceSpan` (or an explicit
   `Throw(..., SourceSpan, ...)` overload). Hosting preserves it in
   `DiagnosticResult.SourceSpan`, and the CLI appends the location to the
   diagnostic text. `ErrorReporter` also passes the span to
   `IErrorMessageProvider.GetMessage(code, sourceSpan, args)`; the default
   provider prepends `file:line:column` when the formatted message does not
   already contain a file prefix, while the legacy overload and templates are
   unchanged.

## Ranges

| Range | Subsystem | Count | Status |
|---|---|---|---|
| 1000–1099 | General | 2 | stable |
| 1100–1199 | Lexer | 3 | stable |
| 1200–1299 | Parser | 18 | stable |
| 1300–1399 | Code generator (CodeGen) | 20 | stable |
| 1400–1499 | DirectAssembler | 5 | stable |
| 1500+ | - | 0 | free |

**48** codes are defined in total.

---

## General codes (1000–1099)

| Code | Value | Template | When it occurs |
|---|---:|---|---|
| `NotSupported` | 1000 | `Not supported: {0}` | The operation/function is unavailable in the current configuration. Used rarely - mainly for features disabled by a build flag. |
| `NotImplemented` | 1001 | `Feature not implemented: {0}` | The functionality is not implemented yet. Usually - stubs in unfinished branches. |

---

## Lexer (1100–1199)

| Code | Value | Template | When it occurs |
|---|---:|---|---|
| `Lexer_UnexpectedCharacter` | 1100 | `Unexpected character '{0}' at line {1}, column {2}` | The character cannot start any token. Placeholders: character, line, column. |
| `Lexer_InvalidNumber` | 1101 | `Invalid number literal '{0}' at {1}:{2}` | Invalid format or overflow of a numeric literal. |
| `Lexer_UnterminatedString` | 1102 | `Unterminated string starting at {0}:{1}` | A string literal is not closed before the end of the line/file. |

---

## Parser (1200–1299)

> **File prefix convention.** All error codes in the 1200–1217 range, except
> `Parser_IncludeAmbiguous` and `Parser_IncludeNotFound`, start their template
> with `{0}` = source file name (provided by `Parser._fileName`).
> The two include-related codes are thrown from `ProjectBuilder.ReadInclude`, where
> the file name is already included in the message text, so they do not require the prefix.

| Code | Value | Template | When it occurs |
|---|---:|---|---|
| `Parser_UnknownType` | 1200 | `{0}: unknown type '{1}'` | Unknown type in a declaration or expression. Placeholders: file, type name. |
| `Parser_ExpectedToken` | 1201 | `{0}: expected '{1}', got '{2}' at {3}:{4}` | A specific token was expected, but another was received. Placeholders: file, expected, received, line, column. |
| `Parser_UnexpectedToken` | 1202 | `{0}: unexpected token {1} ('{2}') at {3}:{4}` | The token is unexpected in this grammatical position. Placeholders: file, token type, token value, line, column. |
| `Parser_InvalidAssignment` | 1203 | `{0}: invalid assignment target` | The LHS of an assignment is not an lvalue, or the types are incompatible. Placeholder: file. |
| `Parser_ArraySizeNotConstant` | 1204 | `{0}: array size must be constant` | The array size does not reduce to a constant expression. Placeholder: file. |
| `Parser_UnknownDirective` | 1205 | `{0}: unknown preprocessor directive: #{1}` | A preprocessor/assembler directive is not recognized. Placeholders: file, directive. |
| `Parser_StructNotDefined` | 1206 | `{0}: struct '{1}' is not defined` | An undeclared struct is used. Placeholders: file, struct name. |
| `Parser_InvalidCharLiteral` | 1207 | `{0}: char literal '{1}' is invalid` | The character literal is empty or too long. Placeholders: file, literal. |
| `Parser_IncludeAmbiguous` | 1208 | `The file {0} exists in both {1} and {2}; please select a specific file.` | `include` found multiple candidates with the same name. Placeholders: file, path 1, path 2. Thrown from `ProjectBuilder.ReadInclude` — file prefix not used. |
| `Parser_IncludeNotFound` | 1209 | `The file {0} not found in "{1}" and "{2}"` | The `include` was not found in the project files or the `include` folder. Placeholders: file, path 1, path 2. Thrown from `ProjectBuilder.ReadInclude` — file prefix not used. |
| `Parser_NestingTooDeep` | 1210 | `{0}: nesting level exceeds the limit of {1}` | The recursive descent exceeded the allowed nesting depth. Placeholders: file, the maximum allowed depth. Guards against stack overflow on nested parentheses, unary operators, and assignment chains. |
| `Parser_UnclosedDirective` | 1211 | `{0}: unterminated #{1} directive at {2}:{3}` | An `#if`/`#ifdef`/`#ifndef` block is not closed by `#endif` before EOF. Placeholders: file, directive name, line, column of the opening `#`. |
| `Parser_UnexpectedDirective` | 1212 | `{0}: unexpected #{1} directive without matching #if at {2}:{3}` | `#else`, `#elif` or `#endif` has no opening conditional directive. Placeholders: file, directive name, line, column. |
| `Parser_DuplicateElse` | 1213 | `{0}: #{1} after #else in conditional block at {2}:{3}` | `#else` appears twice in one conditional block, or `#elif` appears after `#else`. Placeholders: file, directive name, line, column. |
| `Parser_InvalidDirectiveSyntax` | 1214 | `{0}: invalid syntax of #{1} directive at {2}:{3}: {4}` | Malformed directive: missing macro name, extra tokens, unterminated parameter list, duplicate parameter, variadic macro (not supported). Placeholders: file, directive name, line, column, detail. |
| `Parser_InvalidDirectiveExpression` | 1215 | `{0}: invalid expression in #{1} directive at {2}:{3}: {4}` | Missing or invalid integer constant expression in `#if`/`#elif`, including division by zero and malformed `defined`. Placeholders: file, directive name, line, column, detail. |
| `Parser_MacroArgumentCountMismatch` | 1216 | `{0}: macro '{1}' expects {2} argument(s), got {3} at {4}:{5}` | A function-like macro is invoked with the wrong number of arguments. Placeholders: file, macro name, expected count, actual count, line, column. |
| `Parser_MacroExpansionTooDeep` | 1217 | `{0}: macro expansion limit of {1} exceeded at {2}:{3}` | Macro expansion produced more tokens than the safety limit (guards against runaway recursion). Placeholders: file, token limit, line, column. |

## Code generator (1300–1399)

| Code | Value | Template | When it occurs |
|---|---:|---|---|
| `CodeGen_UnknownTypeSize` | 1300 | `Unknown type '{0}' for memory size` | Failed to determine the type size during generation. |
| `CodeGen_UnknownOpCodeSize` | 1301 | `Unknown opcode size: {0}` | Unknown operand size code. |
| `CodeGen_UnknownStructType` | 1302 | `Unknown struct type '{0}'` | Unknown struct type. |
| `CodeGen_UnknownField` | 1303 | `Field '{0}' not found in struct '{1}'` | Access to a nonexistent field. |
| `CodeGen_NonStructAccess` | 1304 | `'{0}' is not a struct or pointer to struct` | Field access on a non-struct. |
| `CodeGen_InvalidDotAccess` | 1305 | `Dot access only for simple variables` | Dot access to an invalid member. |
| `CodeGen_UndefinedVariable` | 1306 | `Undefined variable '{0}'` | Use of an undeclared variable. |
| `CodeGen_CannotGetRegisterAddress` | 1307 | `Cannot take address of register variable '{0}'` | Attempt to take the address of a register variable. |
| `CodeGen_NonIndexableType` | 1308 | `'{0}' is not an array or pointer` | Indexing a non-array and non-pointer. |
| `CodeGen_UnknownFunction` | 1309 | `Function '{0}' not found` | Call to an unknown function. |
| `CodeGen_ArgumentCountMismatch` | 1310 | `Argument count mismatch for function '{0}'` | The number of arguments does not match the signature. |
| `CodeGen_ParameterNotInRegister` | 1311 | `Parameter '{0}' not allocated to a register` | The parameter must be in a register but is not allocated. |
| `CodeGen_UnknownPointedType` | 1312 | `Cannot determine pointed type for dereference` | The pointed-to type is not determined. |
| `CodeGen_DirectStructLoadStore` | 1313 | `Direct load/store of struct variable '{0}' is not supported` | Direct load/store of a struct without accessing fields. |
| `CodeGen_BreakOutsideLoop` | 1314 | `Operator "break" outside loop` | `break` outside a loop. |
| `CodeGen_ContinueOutsideLoop` | 1315 | `Operator "continue" outside loop` | `continue` outside a loop. |
| `CodeGen_AssignmentToConst` | 1316 | `Cannot assign to const '{0}'` | Assignment to a `const` entity (`=`, `+=`, `*p =`, `arr[i] =`). See the "Constness" section in the compiler README. |
| `CodeGen_IncrementOfConst` | 1317 | `Cannot increment/decrement const '{0}'` | `++`/`--` on a `const` (prefix and postfix, `*p`, `arr[i]`). |
| `CodeGen_DuplicateLabel` | 1318 | `Label '{0}' is already defined in function '{1}'` | Two `name:` definitions with the same name in one function. |
| `CodeGen_UndefinedLabel` | 1319 | `Undefined label '{0}' in function '{1}'` | `goto name`, `goto *expr`, or `&&name` references a label that is not defined in the current function. |
| `CodeGen_NotEnoughRegisters` | 1320 | `Not enough registers to map scratch roles around locked registers` | Inline asm locks leave no free register for a remapped scratch role (for example, `r22` and all of `r4..r21` are locked). |
| `CodeGen_ArgumentIndexOutOfRange` | 1321 | `ABI argument index {0} is out of range (supported: 0..3)` | Internal ABI guard: `RegisterMap.Arg` was called with an index outside `0..3`; not reachable from C source. |

> The **`const`-correctness group** (1316–1317) was added in 0.7.2. The
> **label diagnostics** 1318–1319 were added with function-scoped labels,
> `goto`, and computed goto. **Register-mapping diagnostics** 1320–1321
> were added together with switching `RegisterMap` from raw exceptions to
> `ErrorReporter.Throw`. Do not reuse existing values.

---

## DirectAssembler (1400–1499)

| Code | Value | Template | When it occurs |
|---|---:|---|---|
| `Asm_UndefinedLabel` | 1400 | `Undefined label '{0}' at position '{1}'` | Reference to an undefined label. |
| `Asm_DuplicateLabel` | 1401 | `Label '{0}' already defined at position {1}` | A label is declared more than once. |
| `Asm_InvalidInstruction` | 1402 | `Invalid instruction syntax: {0}` | Invalid operands or instruction format. |
| `Asm_UnknownRegister` | 1403 | `Unknown register '{0}'` | The register is not recognized. |
| `Asm_UnknownMnemonic` | 1404 | `Unknown mnemonic '{0}'` | The mnemonic is not recognized. |

> **Note on `Asm_UndefinedLabel`:** the template wraps `{1}` in quotes
> (`at position '{1}'`), unlike `Asm_DuplicateLabel` (`at position {1}`).
> This is most likely a typo. It has not been fixed yet - the test
> `NumericContract_IsStable` pins the number but **not** the text; if you
> change the template, add a regression test for the exact string.

---

## How to add a new code

1. **Choose a number** at the end of the corresponding hundred. Never reuse
   deleted numbers - they may have made it into someone's logs.
2. **Add it to `ErrorCode.cs`** at the end of its group, with a `///` description
   and `<remarks>` if the semantics are non-obvious.
3. **Add an entry to `DefaultErrorMessageProvider.templates`**:
   `{ ErrorCode.YourCode, "Your template with {0}" }`.
4. **Add `[InlineData]` to `NumericContract_IsStable`** - this pins the number.
5. **Add `[InlineData]` to the `GetMessage_*` test** - this pins the text
   (otherwise an accidental template edit will slip through).
6. **Update this table** and `docs/METRICS.md` if it counts the number of codes.

Invariants checked automatically by tests:

- `DefaultTemplates_HasEntryForEveryDefinedCode` - every `ErrorCode` is in the dictionary.
- `GetMessage_EveryDefinedCode_DoesNotThrow` - no code throws without arguments.
- `NumericContract_IsStable` - the hardcoded numbers have not moved.

## How to override text

```csharp
using System.Collections.Frozen;
using Nantuc.Kernel.Diagnostics;

var overrides = new Dictionary<ErrorCode, string>
{
    [ErrorCode.Parser_UnknownType] = "Unknown type "{0}"",
    [ErrorCode.CodeGen_AssignmentToConst] = "Cannot assign to const variable "{0}"",
}.ToFrozenDictionary();

var provider = new DefaultErrorMessageProvider(overrides);
var thrower = new ErrorReporter(provider);

// Then - as usual:
thrower.Throw(ErrorCode.Parser_UnknownType, (DiagnosticData)"Foo");
// -> CodeException: "Unknown type "Foo""
```

The semantics are a **merge over the defaults**, not a replacement: codes that are not in
`overrides` continue to work from the standard set. This is the regression test
`Overrides_MergeWithDefaults_Regression`.

`IErrorMessageProvider.Default` is a singleton with the standard set. For
global localization, replace the provider at the `ErrorReporter` level
(create a new instance) - `Default` is not mutated.

## Examples

**Basic usage:**

```csharp
var thrower = new ErrorReporter(provider: null); // -> Default

// One argument
thrower.Throw(ErrorCode.Parser_UnknownType, (DiagnosticData)"Foo");
// CodeException: "Unknown type 'Foo'"

// Multiple arguments, mixed types
thrower.Throw(
    ErrorCode.Parser_ExpectedToken,
    (DiagnosticData)"main.nc",     // file
    (DiagnosticData)"';'",         // expected
    (DiagnosticData)"'}'",         // got
    (DiagnosticData)10,            // line
    (DiagnosticData)5);            // column
// CodeException: "main.nc: expected ';', got '}' at 10:5"
```

**In an expression (generic form):**

```csharp
// No separate throw branch needed
string? value = null;
return value ?? thrower.Throw<string>(ErrorCode.NotSupported, (DiagnosticData)"missing");
```

**Catching and parsing:**

```csharp
try
{
    compiler.Compile(source);
}
catch (CodeException ex)
{
    Console.Error.WriteLine($"[{ex.NumericCode}] {ex.ErrorCode}: {ex.Message}");
    // [1200] Parser_UnknownType: main.nc: unknown type 'Foo'
}
```

**Culture-invariance:** numbers in `DiagnosticData` are formatted via
`CultureInfo.InvariantCulture`. This is checked by the test
`ImplicitConversions_AreCultureIndependent` - messages in logs/JSON do not
depend on the current thread culture.

## Links

- [`ErrorCode.cs`](../src/Nantuc.Diagnostics/ErrorCode.cs) - definitions.
- [`DefaultErrorMessageProvider.cs`](../src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs) - templates.
- [`DiagnosticData.cs`](../src/Nantuc.Diagnostics/DiagnosticData.cs) - arguments.
- [`ErrorReporter.cs`](../src/Nantuc.Diagnostics/ErrorReporter.cs) - facade.
- [`CodeException.cs`](../src/Nantuc.Diagnostics/CodeException.cs) - exception.
- [`Nantuc.Diagnostics/README.md`](../src/Nantuc.Diagnostics/README.md) - module overview.
