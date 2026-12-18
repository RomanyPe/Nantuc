# Code Metrics Report

Path: `Nantuc.slnx`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 1866 |
| C# files | 310 |
| Total lines | 32925 |
| C# classes | 286 |
| C# records | 34 |
| C# enums | 15 |
| Analysed LOC | 11379 |
| Cognitive avg | 1.7 |
| Cognitive median | 0 |
| Cognitive p90 | 5 |
| Cognitive max | 55 |
| Cyclomatic avg | 2.7 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 6 |
| Cyclomatic max | 56 |
| MI avg | 76.7 |
| MI minimum | 25.0 |

Highest risk member: `FunctionAbiTable.Build` (cognitive 55, cyclomatic 28) — `FunctionAbiTable.cs:59`
Lowest maintainability: `CfgBuilder.Stmt` (MI 25.0) — `CfgBuilder.cs:76`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 1720 |
| Moderate | 6-10 | 75 |
| High | 11-20 | 52 |
| Severe | 21+ | 19 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 1866 member(s).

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
| src/Nantuc.VmApplication.Extension/Disassembler/Disassembler.cs | 12 | Disassembler. | Disassemble | 31 | 16 | 70 | 4 | 1 | 33.4 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Binary.cs | 13 | ExpressionGenerator | GenerateBinaryOp | 26 | 31 | 63 | 2 | 2 | 32.2 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Calls.cs | 43 | ExpressionGenerator | GenerateFunctionCall | 26 | 19 | 38 | 3 | 2 | 39.3 |
| src/Nantuc.VmApplication.Extension/Disassembler/StringDisassembler.cs | 105 | StringDisassembler | WriteSectionData | 26 | 11 | 21 | 4 | 6 | 48.5 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/VariableAccessAnalyzer.cs | 18 | VariableAccessAnalyzer | CollectAddressTakenVars | 24 | 28 | 59 | 4 | 1 | 34.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Conditions.cs | 83 | ExpressionGenerator | GenerateComparisonJump | 23 | 18 | 37 | 2 | 4 | 42.6 |
| src/Nantuc.Compiler/C/Lexer/Lexer.cs | 26 | Lexer | Tokenize | 22 | 14 | 21 | 2 | 0 | 49.0 |
| src/Nantuc.Compiler/Asm/IR/IROptimizer.cs | 15 | IROptimizer | Optimize | 22 | 9 | 24 | 5 | 2 | 49.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementTypeResolver.cs | 123 | StatementTypeResolver | ResolveRootStructType | 21 | 18 | 24 | 3 | 1 | 46.5 |
| src/Nantuc.VmApplication/Default/RamFileService.cs | 80 | RamFileService | Normalize | 21 | 16 | 27 | 3 | 1 | 45.3 |
| src/Nantuc.Compiler/C/StructLayout.cs | 48 | StructLayout | Resolve | 21 | 10 | 23 | 4 | 2 | 48.4 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.DataSection.cs | 85 | AssemblerParser | TryAddStringData | 19 | 23 | 43 | 4 | 3 | 38.5 |

