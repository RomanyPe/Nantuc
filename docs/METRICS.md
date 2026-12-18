# Code Metrics Report

Path: `Nantuc.slnx`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 1888 |
| C# files | 314 |
| Total lines | 33758 |
| C# classes | 290 |
| C# records | 34 |
| C# enums | 15 |
| Analysed LOC | 11736 |
| Cognitive avg | 1.8 |
| Cognitive median | 0 |
| Cognitive p90 | 5 |
| Cognitive max | 64 |
| Cyclomatic avg | 2.8 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 6 |
| Cyclomatic max | 56 |
| MI avg | 76.6 |
| MI minimum | 23.2 |

Highest risk member: `Parser.ParseInlineAsm` (cognitive 64, cyclomatic 32) — `Parser.Statements.cs:188`
Lowest maintainability: `CfgBuilder.Stmt` (MI 23.2) — `CfgBuilder.cs:76`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 1736 |
| Moderate | 6-10 | 74 |
| High | 11-20 | 55 |
| Severe | 21+ | 23 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 1888 member(s).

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
| src/Nantuc.VmApplication.Extension/Disassembler/Disassembler.cs | 12 | Disassembler. | Disassemble | 31 | 16 | 70 | 4 | 1 | 33.4 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Binary.cs | 13 | ExpressionGenerator | GenerateBinaryOp | 27 | 33 | 67 | 2 | 2 | 31.3 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Calls.cs | 49 | ExpressionGenerator | GenerateFunctionCall | 26 | 19 | 38 | 3 | 2 | 39.2 |
| src/Nantuc.VmApplication.Extension/Disassembler/StringDisassembler.cs | 105 | StringDisassembler | WriteSectionData | 26 | 11 | 21 | 4 | 6 | 48.5 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/VariableAccessAnalyzer.cs | 18 | VariableAccessAnalyzer | CollectAddressTakenVars | 24 | 28 | 59 | 4 | 1 | 34.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Conditions.cs | 83 | ExpressionGenerator | GenerateComparisonJump | 23 | 18 | 37 | 2 | 4 | 42.6 |
| src/Nantuc.Compiler/C/Lexer/Lexer.cs | 26 | Lexer | Tokenize | 22 | 14 | 21 | 2 | 0 | 49.0 |
| src/Nantuc.Compiler/Asm/IR/IROptimizer.cs | 15 | IROptimizer | Optimize | 22 | 9 | 24 | 5 | 2 | 49.6 |
| src/Nantuc.Compiler/C/CodeGenerator/Statement/StatementTypeResolver.cs | 123 | StatementTypeResolver | ResolveRootStructType | 21 | 18 | 24 | 3 | 1 | 46.5 |

