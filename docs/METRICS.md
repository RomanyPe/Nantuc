# Code Metrics Report

Path: `Nantuc.slnx`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 1880 |
| C# files | 322 |
| Total lines | 35525 |
| C# classes | 293 |
| C# records | 33 |
| C# enums | 14 |
| Analysed LOC | 12048 |
| Cognitive avg | 1.8 |
| Cognitive median | 0 |
| Cognitive p90 | 5 |
| Cognitive max | 64 |
| Cyclomatic avg | 2.8 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 6 |
| Cyclomatic max | 49 |
| MI avg | 76.5 |
| MI minimum | 21.4 |

Highest risk member: `Parser.ParseInlineAsm` (cognitive 64, cyclomatic 32) — `Parser.Statements.cs:251`
Lowest maintainability: `CfgBuilder.Stmt` (MI 21.4) — `CfgBuilder.cs:103`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 1726 |
| Moderate | 6-10 | 75 |
| High | 11-20 | 53 |
| Severe | 21+ | 26 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 1880 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Compiler/C/Parser/Parser.Statements.cs | 251 | Parser | ParseInlineAsm | 64 | 32 | 71 | 5 | 0 | 30.9 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionCtx/FunctionAbiTable.cs | 60 | FunctionAbiTable | Build | 55 | 28 | 56 | 4 | 2 | 34.0 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/InterferenceGraph.cs | 10 | InterferenceGraph | Build | 53 | 20 | 25 | 6 | 3 | 44.3 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionCtx/FunctionAbiTable.cs | 188 | FunctionAbiTable | Visit | 50 | 39 | 95 | 3 | 3 | 27.6 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/RegisterAllocator.cs | 49 | RegisterAllocator | AllocateRegisters | 48 | 26 | 50 | 5 | 4 | 35.1 |
| src/Nantuc.Compiler/C/CodeGenerator/InlineAsmAnalysis.cs | 19 | InlineAsmAnalysis | Visit | 47 | 38 | 90 | 3 | 2 | 28.8 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CfgBuilder.cs | 103 | CfgBuilder | Stmt | 47 | 36 | 159 | 4 | 1 | 21.4 |
| src/Nantuc.VmApplication.Extension/Disassembler/NanasmDecompiler.cs | 59 | NanasmDecompiler | Decompile | 42 | 34 | 78 | 4 | 2 | 29.9 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/Liveness.cs | 11 | Liveness | Run | 41 | 18 | 27 | 4 | 2 | 44.0 |
| src/Nantuc.Compiler/Asm/Parser/AssemblerParser.Lexing.cs | 37 | AssemblerParser | SplitStatements | 36 | 20 | 34 | 4 | 1 | 42.3 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CfgBuilder.cs | 335 | CfgBuilder | Expr | 33 | 26 | 67 | 3 | 2 | 33.8 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/CoalescingColorer.cs | 186 | CoalescingColorer | AssignColors | 32 | 17 | 26 | 3 | 0 | 45.0 |
| src/Nantuc.VmApplication.Extension/Disassembler/Disassembler.cs | 27 | Disassembler | Disassemble | 31 | 16 | 67 | 4 | 3 | 34.0 |
| src/Nantuc.Compiler/C/CodeGenerator/FunctionGen/FunctionLabelCollector.cs | 20 | FunctionLabelCollector | Collect | 27 | 41 | 109 | 4 | 3 | 25.8 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Binary.cs | 13 | ExpressionGenerator | GenerateBinaryOp | 27 | 33 | 67 | 2 | 2 | 31.3 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Calls.cs | 49 | ExpressionGenerator | GenerateFunctionCall | 26 | 19 | 38 | 3 | 2 | 39.1 |
| src/Nantuc.VmApplication.Extension/Disassembler/StringDisassembler.cs | 105 | StringDisassembler | WriteSectionData | 26 | 11 | 21 | 4 | 6 | 48.5 |
| src/Nantuc.Compiler/C/CodeGenerator/RegistersAlloc/VariableAccessAnalyzer.cs | 18 | VariableAccessAnalyzer | CollectAddressTakenVars | 24 | 29 | 62 | 4 | 1 | 33.9 |
| src/Nantuc.Compiler/C/CodeGenerator/Expression/ExpressionGenerator.Conditions.cs | 83 | ExpressionGenerator | GenerateComparisonJump | 23 | 18 | 37 | 2 | 4 | 42.6 |
| src/Nantuc.Compiler/C/Lexer/Lexer.cs | 26 | Lexer | Tokenize | 22 | 14 | 21 | 2 | 0 | 49.0 |

