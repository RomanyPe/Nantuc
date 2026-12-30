# Code Metrics Report

Path: `src/Nantuc.Compiler/Nantuc.Compiler.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 693 |
| C# files | 122 |
| Total lines | 11034 |
| C# classes | 122 |
| C# records | 6 |
| C# enums | 1 |
| Analysed LOC | 4699 |
| Cognitive avg | 2.8 |
| Cognitive median | 1 |
| Cognitive p90 | 8 |
| Cognitive max | 21 |
| Cyclomatic avg | 3.8 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 9 |
| Cyclomatic max | 44 |
| MI avg | 73.2 |
| MI minimum | 32.3 |

Highest risk member: `Parser.ParseUnary` (cognitive 21, cyclomatic 24) — `Parser.Expressions.cs:201`
Lowest maintainability: `AssemblerParser.DispatchInstruction` (MI 32.3) — `AssemblerParser.Instructions.cs:43`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 577 |
| Moderate | 6-10 | 68 |
| High | 11-20 | 44 |
| Severe | 21+ | 4 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 693 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Compiler/C/Parser/Parser.Expressions.cs | 201 | Parser | ParseUnary | 21 | 24 | 30 | 2 | 0 | 43.2 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementTypeResolver.cs | 123 | StatementTypeResolver | ResolveRootStructType | 21 | 18 | 24 | 3 | 1 | 46.6 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionGen/FunctionGenerator.Prologue.cs | 92 | FunctionGenerator | EmitAbiParameterMoves | 21 | 10 | 21 | 4 | 2 | 49.2 |
| src/Nantuc.Compiler/C/StructLayout.cs | 51 | StructLayout | Resolve | 21 | 10 | 23 | 4 | 2 | 48.4 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.DataSection.cs | 85 | AssemblerParser | TryAddStringData | 19 | 23 | 43 | 4 | 3 | 38.5 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Sizeof.cs | 87 | ExpressionGenerator | GetIndexedElemSizeBytes | 19 | 12 | 15 | 3 | 1 | 52.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Assignment.cs | 151 | ExpressionGenerator | GenerateSimpleAssignment | 18 | 12 | 26 | 3 | 3 | 46.6 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CoalescingColorer.cs | 115 | CoalescingColorer | Coalesce | 18 | 12 | 23 | 4 | 0 | 46.7 |
| src/Nantuc.Compiler/C/Parser/Parser.Expressions.cs | 366 | Parser | ParsePostfixMemberAndIncrement | 18 | 12 | 22 | 3 | 1 | 48.8 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementGenerator.InlineAsm.cs | 20 | StatementGenerator | GenerateInlineAsm | 18 | 11 | 27 | 3 | 1 | 45.5 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/Liveness.cs | 18 | Liveness | InitializeBlocks | 18 | 8 | 8 | 4 | 2 | 61.5 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Binary.cs | 169 | ExpressionGenerator | MayAliasWithExpr | 17 | 20 | 18 | 2 | 2 | 49.8 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Conditions.cs | 12 | ExpressionGenerator | GenerateCondition | 17 | 12 | 21 | 2 | 3 | 49.3 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.Lexing.cs | 59 | AssemblerParser | ProcessDataLine | 17 | 10 | 29 | 3 | 1 | 46.0 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Sizeof.cs | 50 | ExpressionGenerator | GetVariableTypeSize | 17 | 10 | 14 | 3 | 1 | 53.5 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.Lexing.cs | 10 | AssemblerParser | ProcessLines | 17 | 9 | 13 | 4 | 1 | 56.7 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionGen/FunctionGenerator.Prologue.cs | 41 | FunctionGenerator | EmitParameterMarshalling | 17 | 9 | 24 | 4 | 2 | 47.0 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementGenerator.InlineAsm.cs | 75 | StatementGenerator | ValidateBridgeVariable | 16 | 13 | 16 | 2 | 2 | 51.8 |
| src/Nantuc.Compiler/C/CodeGenerator/RegisterMap.cs | 56 | RegisterMap | Create | 16 | 12 | 29 | 3 | 3 | 44.9 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementTypeResolver.cs | 33 | StatementTypeResolver | GetArrayElem | 16 | 11 | 16 | 3 | 1 | 52.1 |

