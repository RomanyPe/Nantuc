# Code Metrics Report

Path: `src/Nantuc.Compiler/Nantuc.Compiler.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 536 |
| C# files | 114 |
| Total lines | 9684 |
| C# classes | 113 |
| C# records | 6 |
| C# enums | 1 |
| Analysed LOC | 4273 |
| Cognitive avg | 3.6 |
| Cognitive median | 1 |
| Cognitive p90 | 10 |
| Cognitive max | 55 |
| Cyclomatic avg | 4.4 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 10 |
| Cyclomatic max | 48 |
| MI avg | 72.6 |
| MI minimum | 25.0 |

Highest risk member: `FunctionAbiTable.Build` (cognitive 55, cyclomatic 28) — `FunctionAbiTable.cs:59`
Lowest maintainability: `CfgBuilder.Stmt` (MI 25.0) — `CfgBuilder.cs:76`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 436 |
| Moderate | 6-10 | 48 |
| High | 11-20 | 36 |
| Severe | 21+ | 16 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 536 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionCtx/FunctionAbiTable.cs | 59 | FunctionAbiTable | Build | 55 | 28 | 51 | 4 | 2 | 35.2 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/InterferenceGraph.cs | 10 | InterferenceGraph | Build | 53 | 20 | 25 | 6 | 3 | 44.3 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionCtx/FunctionAbiTable.cs | 167 | FunctionAbiTable | Visit | 46 | 34 | 87 | 3 | 3 | 29.5 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/RegisterAllocator.cs | 31 | RegisterAllocator | AllocateRegisters | 45 | 24 | 44 | 5 | 3 | 37.3 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/Liveness.cs | 11 | Liveness | Run | 41 | 18 | 27 | 4 | 2 | 44.0 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CfgBuilder.cs | 76 | CfgBuilder | Stmt | 36 | 28 | 131 | 3 | 1 | 25.0 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.Lexing.cs | 37 | AssemblerParser | SplitStatements | 36 | 20 | 34 | 4 | 1 | 42.3 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CfgBuilder.cs | 258 | CfgBuilder | Expr | 33 | 25 | 64 | 3 | 2 | 34.5 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Binary.cs | 13 | ExpressionGenerator | GenerateBinaryOp | 26 | 31 | 63 | 2 | 2 | 32.2 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Calls.cs | 43 | ExpressionGenerator | GenerateFunctionCall | 26 | 19 | 38 | 3 | 2 | 39.3 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/VariableAccessAnalyzer.cs | 18 | VariableAccessAnalyzer | CollectAddressTakenVars | 24 | 28 | 59 | 4 | 1 | 34.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Conditions.cs | 83 | ExpressionGenerator | GenerateComparisonJump | 23 | 18 | 37 | 2 | 4 | 42.6 |
| src/Nantuc.Compiler/C/Lexer/Lexer.cs | 26 | Lexer | Tokenize | 22 | 14 | 21 | 2 | 0 | 49.0 |
| src/Nantuc.Compiler/Asm/IR/IROptimizer.cs | 15 | IROptimizer | Optimize | 22 | 9 | 24 | 5 | 2 | 49.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementTypeResolver.cs | 123 | StatementTypeResolver | ResolveRootStructType | 21 | 18 | 24 | 3 | 1 | 46.5 |
| src/Nantuc.Compiler/C/StructLayout.cs | 48 | StructLayout | Resolve | 21 | 10 | 23 | 4 | 2 | 48.4 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.DataSection.cs | 85 | AssemblerParser | TryAddStringData | 19 | 23 | 43 | 4 | 3 | 38.5 |
| src/Nantuc.Compiler/C/Parser/Parser.Expressions.cs | 201 | Parser | ParseUnary | 19 | 22 | 26 | 2 | 0 | 45.4 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Sizeof.cs | 87 | ExpressionGenerator | GetIndexedElemSizeBytes | 19 | 12 | 15 | 3 | 1 | 52.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.PointerOps.cs | 139 | ExpressionGenerator | TryResolveExprType | 18 | 29 | 51 | 2 | 2 | 36.4 |

