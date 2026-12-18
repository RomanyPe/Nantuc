# Code Metrics Report

Path: `src/Nantuc.Compiler/Nantuc.Compiler.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 552 |
| C# files | 117 |
| Total lines | 10337 |
| C# classes | 116 |
| C# records | 6 |
| C# enums | 1 |
| Analysed LOC | 4601 |
| Cognitive avg | 3.9 |
| Cognitive median | 1 |
| Cognitive p90 | 11 |
| Cognitive max | 64 |
| Cyclomatic avg | 4.5 |
| Cyclomatic median | 2 |
| Cyclomatic p90 | 10 |
| Cyclomatic max | 44 |
| MI avg | 72.5 |
| MI minimum | 23.2 |

Highest risk member: `Parser.ParseInlineAsm` (cognitive 64, cyclomatic 32) — `Parser.Statements.cs:188`
Lowest maintainability: `CfgBuilder.Stmt` (MI 23.2) — `CfgBuilder.cs:76`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 446 |
| Moderate | 6-10 | 47 |
| High | 11-20 | 39 |
| Severe | 21+ | 20 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 552 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Compiler/C/Parser/Parser.Statements.cs | 188 | Parser | ParseInlineAsm | 64 | 32 | 71 | 5 | 0 | 30.9 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionCtx/FunctionAbiTable.cs | 60 | FunctionAbiTable | Build | 55 | 28 | 56 | 4 | 2 | 34.0 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/InterferenceGraph.cs | 10 | InterferenceGraph | Build | 53 | 20 | 25 | 6 | 3 | 44.3 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionCtx/FunctionAbiTable.cs | 188 | FunctionAbiTable | Visit | 49 | 35 | 89 | 3 | 3 | 29.0 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/RegisterAllocator.cs | 47 | RegisterAllocator | AllocateRegisters | 48 | 26 | 50 | 5 | 4 | 35.1 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CfgBuilder.cs | 76 | CfgBuilder | Stmt | 47 | 33 | 143 | 4 | 1 | 23.2 |
| src/Nantuc.Compiler/C/CodeGenerator/InlineAsmAnalysis.cs | 19 | InlineAsmAnalysis | Visit | 46 | 34 | 84 | 3 | 2 | 30.2 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/Liveness.cs | 11 | Liveness | Run | 41 | 18 | 27 | 4 | 2 | 44.0 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.Lexing.cs | 37 | AssemblerParser | SplitStatements | 36 | 20 | 34 | 4 | 1 | 42.3 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CfgBuilder.cs | 283 | CfgBuilder | Expr | 33 | 25 | 64 | 3 | 2 | 34.5 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CoalescingColorer.cs | 186 | CoalescingColorer | AssignColors | 32 | 17 | 26 | 3 | 0 | 45.0 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Binary.cs | 13 | ExpressionGenerator | GenerateBinaryOp | 27 | 33 | 67 | 2 | 2 | 31.3 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Calls.cs | 49 | ExpressionGenerator | GenerateFunctionCall | 26 | 19 | 38 | 3 | 2 | 39.2 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/VariableAccessAnalyzer.cs | 18 | VariableAccessAnalyzer | CollectAddressTakenVars | 24 | 28 | 59 | 4 | 1 | 34.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Conditions.cs | 83 | ExpressionGenerator | GenerateComparisonJump | 23 | 18 | 37 | 2 | 4 | 42.6 |
| src/Nantuc.Compiler/C/Lexer/Lexer.cs | 26 | Lexer | Tokenize | 22 | 14 | 21 | 2 | 0 | 49.0 |
| src/Nantuc.Compiler/Asm/IR/IROptimizer.cs | 15 | IROptimizer | Optimize | 22 | 9 | 24 | 5 | 2 | 49.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementTypeResolver.cs | 123 | StatementTypeResolver | ResolveRootStructType | 21 | 18 | 24 | 3 | 1 | 46.5 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionGen/FunctionGenerator.Prologue.cs | 92 | FunctionGenerator | EmitAbiParameterMoves | 21 | 10 | 21 | 4 | 2 | 49.2 |
| src/Nantuc.Compiler/C/StructLayout.cs | 48 | StructLayout | Resolve | 21 | 10 | 23 | 4 | 2 | 48.4 |

