# Code Metrics Report

Path: `Nantuc.slnx`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 1791 |
| C# files | 306 |
| Total lines | 31265 |
| C# classes | 283 |
| C# records | 30 |
| C# enums | 14 |
| Analysed LOC | 10766 |
| Cognitive avg | 1.6 |
| Cognitive median | 0 |
| Cognitive p90 | 4 |
| Cognitive max | 53 |
| Cyclomatic avg | 2.7 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 6 |
| Cyclomatic max | 56 |
| MI avg | 76.6 |
| MI minimum | 25.0 |

Highest risk member: `InterferenceGraph.Build` (cognitive 53, cyclomatic 20) — `InterferenceGraph.cs:10`
Lowest maintainability: `CfgBuilder.Stmt` (MI 25.0) — `CfgBuilder.cs:76`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 1656 |
| Moderate | 6-10 | 69 |
| High | 11-20 | 50 |
| Severe | 21+ | 16 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 1791 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/InterferenceGraph.cs | 10 | InterferenceGraph | Build | 53 | 20 | 25 | 6 | 3 | 44.3 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/RegisterAllocator.cs | 31 | RegisterAllocator | AllocateRegisters | 45 | 24 | 44 | 5 | 3 | 37.3 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/Liveness.cs | 11 | Liveness | Run | 41 | 18 | 27 | 4 | 2 | 44.0 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CfgBuilder.cs | 76 | CfgBuilder | Stmt | 36 | 28 | 131 | 3 | 1 | 25.0 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.Lexing.cs | 37 | AssemblerParser | SplitStatements | 36 | 20 | 34 | 4 | 1 | 42.3 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CfgBuilder.cs | 258 | CfgBuilder | Expr | 33 | 25 | 64 | 3 | 2 | 34.5 |
| src/Nantuc.VmApplication.Extension/Disassembler/Disassembler.cs | 12 | Disassembler. | Disassemble | 31 | 16 | 70 | 4 | 1 | 33.4 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Binary.cs | 13 | ExpressionGenerator | GenerateBinaryOp | 26 | 31 | 63 | 2 | 2 | 32.2 |
| src/Nantuc.VmApplication.Extension/Disassembler/StringDisassembler.cs | 105 | StringDisassembler | WriteSectionData | 26 | 11 | 21 | 4 | 6 | 48.5 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Calls.cs | 16 | ExpressionGenerator | GenerateFunctionCall | 25 | 17 | 34 | 3 | 1 | 41.0 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/VariableAccessAnalyzer.cs | 18 | VariableAccessAnalyzer | CollectAddressTakenVars | 24 | 28 | 59 | 4 | 1 | 34.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Conditions.cs | 83 | ExpressionGenerator | GenerateComparisonJump | 23 | 18 | 37 | 2 | 4 | 42.6 |
| src/Nantuc.Compiler/C/Lexer/Lexer.cs | 28 | Lexer | Tokenize | 22 | 14 | 20 | 2 | 0 | 49.6 |
| src/Nantuc.Compiler/Asm/IR/IROptimizer.cs | 15 | IROptimizer | Optimize | 22 | 9 | 24 | 5 | 2 | 49.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementTypeResolver.cs | 120 | StatementTypeResolver | ResolveRootStructType | 21 | 18 | 24 | 3 | 1 | 46.5 |
| src/Nantuc.VmApplication/Default/RamFileService.cs | 80 | RamFileService | Normalize | 21 | 16 | 27 | 3 | 1 | 45.3 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.DataSection.cs | 85 | AssemblerParser | TryAddStringData | 19 | 23 | 43 | 4 | 3 | 38.5 |
| src/Nantuc.Compiler/C/Parser/Parser.Expressions.cs | 200 | Parser | ParseUnary | 19 | 22 | 26 | 2 | 0 | 45.4 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Sizeof.cs | 87 | ExpressionGenerator | GetIndexedElemSizeBytes | 19 | 12 | 15 | 3 | 1 | 52.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.PointerOps.cs | 139 | ExpressionGenerator | TryResolveExprType | 18 | 29 | 51 | 2 | 2 | 36.4 |

