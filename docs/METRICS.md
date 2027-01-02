# Code Metrics Report

Path: `Nantuc.slnx`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 2222 |
| C# files | 336 |
| Total lines | 39355 |
| C# classes | 315 |
| C# records | 38 |
| C# enums | 15 |
| Analysed LOC | 13543 |
| Cognitive avg | 1.6 |
| Cognitive median | 0 |
| Cognitive p90 | 5 |
| Cognitive max | 45 |
| Cyclomatic avg | 2.7 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 6 |
| Cyclomatic max | 55 |
| MI avg | 76.0 |
| MI minimum | 27.3 |

Highest risk member: `Parser.DefineMacro` (cognitive 45, cyclomatic 23) — `Parser.Preprocessor.cs:294`
Lowest maintainability: `Processor.Step` (MI 27.3) — `Processor.Step.cs:9`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 2038 |
| Moderate | 6-10 | 107 |
| High | 11-20 | 67 |
| Severe | 21+ | 10 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 2222 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Compiler/C/Parser/Parser.Preprocessor.cs | 294 | Parser | DefineMacro | 45 | 23 | 45 | 4 | 2 | 37.6 |
| src/Nantuc.Compiler/C/Parser/Parser.Preprocessor.cs | 159 | Parser | ProcessDirective | 32 | 30 | 70 | 2 | 6 | 32.0 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionGen/ConstantEvaluator.cs | 35 | ConstantEvaluator | EvaluateBinary | 32 | 22 | 21 | 3 | 3 | 47.4 |
| src/Nantuc.Compiler/C/Parser/Parser.Preprocessor.cs | 427 | Parser | ExpandMacroTokens | 31 | 17 | 55 | 3 | 1 | 35.9 |
| src/Nantuc.Compiler/C/Parser/Parser.Expressions.cs | 243 | Parser | ParseUnary | 21 | 24 | 33 | 2 | 0 | 41.8 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Binary.cs | 169 | ExpressionGenerator | MayAliasWithExpr | 21 | 23 | 21 | 2 | 2 | 47.4 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementTypeResolver.cs | 123 | StatementTypeResolver | ResolveRootStructType | 21 | 19 | 26 | 3 | 1 | 45.5 |
| src/Nantuc.Hosting/Default/RamFileService.cs | 80 | RamFileService | Normalize | 21 | 16 | 27 | 3 | 1 | 45.3 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionGen/FunctionGenerator.Prologue.cs | 94 | FunctionGenerator | EmitAbiParameterMoves | 21 | 10 | 21 | 4 | 2 | 49.2 |
| src/Nantuc.Compiler/C/StructLayout.cs | 51 | StructLayout | Resolve | 21 | 10 | 23 | 4 | 2 | 48.4 |
| src/Nantuc.Compiler/ASM/Parser/AssemblerParser.DataSection.cs | 85 | AssemblerParser | TryAddStringData | 19 | 23 | 43 | 4 | 3 | 38.5 |
| src/Nantuc.Compiler/C/Parser/Parser.Preprocessor.cs | 60 | Parser | Preprocess | 19 | 13 | 43 | 3 | 1 | 39.9 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Sizeof.cs | 87 | ExpressionGenerator | GetIndexedElemSizeBytes | 19 | 12 | 15 | 3 | 1 | 52.6 |
| src/Nantuc.Compiler/C/Parser/Parser.DirectiveExpression.cs | 183 | Parser.DirectiveExpressionEvaluator | ParseRelational | 19 | 10 | 12 | 3 | 0 | 58.1 |
| samples/Nantuc.Samples.Scratch/SnakeGame/SnakeGameOnNantuc.cs | 15 | SnakeGameOnNantuc | Run | 18 | 16 | 52 | 3 | 0 | 36.9 |
| src/Nantuc.Compiler/C/Parser/Parser.DirectiveExpression.cs | 26 | Parser | ExpandDefinedOperators | 18 | 13 | 33 | 3 | 3 | 43.7 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Assignment.cs | 151 | ExpressionGenerator | GenerateSimpleAssignment | 18 | 12 | 26 | 3 | 3 | 46.6 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CoalescingColorer.cs | 115 | CoalescingColorer | Coalesce | 18 | 12 | 23 | 4 | 0 | 46.7 |
| src/Nantuc.Compiler/C/Parser/Parser.Expressions.cs | 422 | Parser | ParsePostfixMemberAndIncrement | 18 | 12 | 22 | 3 | 2 | 48.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementGenerator.InlineAsm.cs | 20 | StatementGenerator | GenerateInlineAsm | 18 | 11 | 34 | 3 | 1 | 42.7 |

