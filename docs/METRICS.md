# Code Metrics Report

Path: `Nantuc.slnx`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 2051 |
| C# files | 324 |
| Total lines | 36316 |
| C# classes | 297 |
| C# records | 33 |
| C# enums | 15 |
| Analysed LOC | 12046 |
| Cognitive avg | 1.5 |
| Cognitive median | 0 |
| Cognitive p90 | 5 |
| Cognitive max | 21 |
| Cyclomatic avg | 2.7 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 6 |
| Cyclomatic max | 49 |
| MI avg | 76.5 |
| MI minimum | 28.5 |

Highest risk member: `Parser.ParseUnary` (cognitive 21, cyclomatic 24) — `Parser.Expressions.cs:201`
Lowest maintainability: `Processor.Step` (MI 28.5) — `Processor.Step.cs:9`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 1885 |
| Moderate | 6-10 | 103 |
| High | 11-20 | 58 |
| Severe | 21+ | 5 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 2051 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Compiler/C/Parser/Parser.Expressions.cs | 201 | Parser | ParseUnary | 21 | 24 | 30 | 2 | 0 | 43.2 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementTypeResolver.cs | 123 | StatementTypeResolver | ResolveRootStructType | 21 | 18 | 24 | 3 | 1 | 46.6 |
| src/Nantuc.VmApplication/Default/RamFileService.cs | 80 | RamFileService | Normalize | 21 | 16 | 27 | 3 | 1 | 45.3 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionGen/FunctionGenerator.Prologue.cs | 92 | FunctionGenerator | EmitAbiParameterMoves | 21 | 10 | 21 | 4 | 2 | 49.2 |
| src/Nantuc.Compiler/C/StructLayout.cs | 51 | StructLayout | Resolve | 21 | 10 | 23 | 4 | 2 | 48.4 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.DataSection.cs | 85 | AssemblerParser | TryAddStringData | 19 | 23 | 43 | 4 | 3 | 38.5 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Sizeof.cs | 87 | ExpressionGenerator | GetIndexedElemSizeBytes | 19 | 12 | 15 | 3 | 1 | 52.6 |
| samples/Nantuc.Samples.Scratch/SnakeGame/SnakeGameOnNantuc.cs | 15 | SnakeGameOnNantuc | Run | 18 | 16 | 52 | 3 | 0 | 36.9 |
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

