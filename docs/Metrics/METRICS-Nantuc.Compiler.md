# Code Metrics Report

Path: `src/Nantuc.Compiler/Nantuc.Compiler.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 748 |
| C# files | 127 |
| Total lines | 12208 |
| C# classes | 130 |
| C# records | 7 |
| C# enums | 1 |
| Analysed LOC | 5258 |
| Cognitive avg | 3.1 |
| Cognitive median | 1 |
| Cognitive p90 | 9 |
| Cognitive max | 45 |
| Cyclomatic avg | 3.9 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 9 |
| Cyclomatic max | 48 |
| MI avg | 72.9 |
| MI minimum | 32.1 |

Highest risk member: `Parser.DefineMacro` (cognitive 45, cyclomatic 23) — `Parser.Preprocessor.cs:292`
Lowest maintainability: `AssemblerParser.DispatchInstruction` (MI 32.1) — `AssemblerParser.Instructions.cs:43`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 616 |
| Moderate | 6-10 | 73 |
| High | 11-20 | 50 |
| Severe | 21+ | 9 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 748 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Compiler/C/Parser/Parser.Preprocessor.cs | 292 | Parser | DefineMacro | 45 | 23 | 45 | 4 | 2 | 37.6 |
| src/Nantuc.Compiler/C/Parser/Parser.Preprocessor.cs | 158 | Parser | ProcessDirective | 32 | 30 | 69 | 2 | 6 | 32.2 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionGen/ConstantEvaluator.cs | 35 | ConstantEvaluator | EvaluateBinary | 32 | 22 | 21 | 3 | 3 | 47.4 |
| src/Nantuc.Compiler/C/Parser/Parser.Preprocessor.cs | 418 | Parser | ExpandMacroTokens | 31 | 17 | 54 | 3 | 1 | 36.2 |
| src/Nantuc.Compiler/C/Parser/Parser.Expressions.cs | 229 | Parser | ParseUnary | 21 | 24 | 30 | 2 | 0 | 43.2 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Binary.cs | 169 | ExpressionGenerator | MayAliasWithExpr | 21 | 23 | 21 | 2 | 2 | 47.4 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementTypeResolver.cs | 123 | StatementTypeResolver | ResolveRootStructType | 21 | 19 | 26 | 3 | 1 | 45.5 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionGen/FunctionGenerator.Prologue.cs | 92 | FunctionGenerator | EmitAbiParameterMoves | 21 | 10 | 21 | 4 | 2 | 49.2 |
| src/Nantuc.Compiler/C/StructLayout.cs | 51 | StructLayout | Resolve | 21 | 10 | 23 | 4 | 2 | 48.4 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.DataSection.cs | 85 | AssemblerParser | TryAddStringData | 19 | 23 | 43 | 4 | 3 | 38.5 |
| src/Nantuc.Compiler/C/Parser/Parser.Preprocessor.cs | 60 | Parser | Preprocess | 19 | 13 | 42 | 3 | 1 | 40.2 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Sizeof.cs | 87 | ExpressionGenerator | GetIndexedElemSizeBytes | 19 | 12 | 15 | 3 | 1 | 52.6 |
| src/Nantuc.Compiler/C/Parser/Parser.DirectiveExpression.cs | 170 | Parser.DirectiveExpressionEvaluator | ParseRelational | 19 | 10 | 12 | 3 | 0 | 58.1 |
| src/Nantuc.Compiler/C/Parser/Parser.DirectiveExpression.cs | 26 | Parser | ExpandDefinedOperators | 18 | 13 | 23 | 3 | 3 | 47.5 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Assignment.cs | 151 | ExpressionGenerator | GenerateSimpleAssignment | 18 | 12 | 26 | 3 | 3 | 46.6 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CoalescingColorer.cs | 115 | CoalescingColorer | Coalesce | 18 | 12 | 23 | 4 | 0 | 46.7 |
| src/Nantuc.Compiler/C/Parser/Parser.Expressions.cs | 394 | Parser | ParsePostfixMemberAndIncrement | 18 | 12 | 22 | 3 | 1 | 48.8 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementGenerator.InlineAsm.cs | 20 | StatementGenerator | GenerateInlineAsm | 18 | 11 | 27 | 3 | 1 | 45.5 |
| src/Nantuc.Compiler/C/Parser/Parser.DirectiveExpression.cs | 216 | Parser.DirectiveExpressionEvaluator | ParseMultiplicative | 18 | 9 | 16 | 3 | 0 | 54.8 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/Liveness.cs | 18 | Liveness | InitializeBlocks | 18 | 8 | 8 | 4 | 2 | 61.5 |

