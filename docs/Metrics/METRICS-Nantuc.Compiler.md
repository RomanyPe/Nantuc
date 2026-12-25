# Code Metrics Report

Path: `src/Nantuc.Compiler/Nantuc.Compiler.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 563 |
| C# files | 122 |
| Total lines | 10744 |
| C# classes | 121 |
| C# records | 6 |
| C# enums | 1 |
| Analysed LOC | 4812 |
| Cognitive avg | 3.9 |
| Cognitive median | 1 |
| Cognitive p90 | 11 |
| Cognitive max | 64 |
| Cyclomatic avg | 4.5 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 10 |
| Cyclomatic max | 44 |
| MI avg | 72.5 |
| MI minimum | 21.4 |

Highest risk member: `Parser.ParseInlineAsm` (cognitive 64, cyclomatic 32) — `Parser.Statements.cs:251`
Lowest maintainability: `CfgBuilder.Stmt` (MI 21.4) — `CfgBuilder.cs:103`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 455 |
| Moderate | 6-10 | 48 |
| High | 11-20 | 38 |
| Severe | 21+ | 22 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 563 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Compiler/C/Parser/Parser.Statements.cs | 251 | Parser | ParseInlineAsm | 64 | 32 | 71 | 5 | 0 | 30.9 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionCtx/FunctionAbiTable.cs | 60 | FunctionAbiTable | Build | 55 | 28 | 56 | 4 | 2 | 34.0 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/InterferenceGraph.cs | 10 | InterferenceGraph | Build | 53 | 20 | 25 | 6 | 3 | 44.3 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionCtx/FunctionAbiTable.cs | 188 | FunctionAbiTable | Visit | 50 | 39 | 95 | 3 | 3 | 27.6 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/RegisterAllocator.cs | 49 | RegisterAllocator | AllocateRegisters | 48 | 26 | 50 | 5 | 4 | 35.1 |
| src/Nantuc.Compiler/C/CodeGenerator/InlineAsmAnalysis.cs | 19 | InlineAsmAnalysis | Visit | 47 | 38 | 90 | 3 | 2 | 28.8 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CfgBuilder.cs | 103 | CfgBuilder | Stmt | 47 | 36 | 159 | 4 | 1 | 21.4 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/Liveness.cs | 11 | Liveness | Run | 41 | 18 | 27 | 4 | 2 | 44.0 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.Lexing.cs | 37 | AssemblerParser | SplitStatements | 36 | 20 | 34 | 4 | 1 | 42.3 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CfgBuilder.cs | 335 | CfgBuilder | Expr | 33 | 26 | 67 | 3 | 2 | 33.8 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CoalescingColorer.cs | 186 | CoalescingColorer | AssignColors | 32 | 17 | 26 | 3 | 0 | 45.0 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionGen/FunctionLabelCollector.cs | 20 | FunctionLabelCollector | Collect | 27 | 41 | 109 | 4 | 3 | 25.8 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Binary.cs | 13 | ExpressionGenerator | GenerateBinaryOp | 27 | 33 | 67 | 2 | 2 | 31.3 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Calls.cs | 49 | ExpressionGenerator | GenerateFunctionCall | 26 | 19 | 38 | 3 | 2 | 39.1 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/VariableAccessAnalyzer.cs | 18 | VariableAccessAnalyzer | CollectAddressTakenVars | 24 | 29 | 62 | 4 | 1 | 33.9 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Conditions.cs | 83 | ExpressionGenerator | GenerateComparisonJump | 23 | 18 | 37 | 2 | 4 | 42.6 |
| src/Nantuc.Compiler/C/Lexer/Lexer.cs | 26 | Lexer | Tokenize | 22 | 14 | 21 | 2 | 0 | 49.0 |
| src/Nantuc.Compiler/Asm/IR/IROptimizer.cs | 15 | IROptimizer | Optimize | 22 | 9 | 24 | 5 | 2 | 49.6 |
| src/Nantuc.Compiler/C/Parser/Parser.Expressions.cs | 201 | Parser | ParseUnary | 21 | 24 | 30 | 2 | 0 | 43.2 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementTypeResolver.cs | 123 | StatementTypeResolver | ResolveRootStructType | 21 | 18 | 24 | 3 | 1 | 46.5 |

