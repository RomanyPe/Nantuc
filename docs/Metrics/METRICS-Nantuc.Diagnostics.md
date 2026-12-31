# Code Metrics Report

Path: `src/Nantuc.Diagnostics/Nantuc.Diagnostics.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 22 |
| C# files | 7 |
| Total lines | 720 |
| C# classes | 4 |
| C# records | 1 |
| C# enums | 1 |
| Analysed LOC | 104 |
| Cognitive avg | 0.5 |
| Cognitive median | 0 |
| Cognitive p90 | 2 |
| Cognitive max | 3 |
| Cyclomatic avg | 4.3 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 4 |
| Cyclomatic max | 51 |
| MI avg | 84.2 |
| MI minimum | 32.0 |

Highest risk member: `ErrorCodeExtension.CreateValidateTable` (cognitive 3, cyclomatic 3) — `ErrorCodeExtension.cs:30`
Lowest maintainability: `ErrorCodeExtension..AsText` (MI 32.0) — `ErrorCodeExtension.cs:56`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 22 |
| Moderate | 6-10 | 0 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 22 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Diagnostics/ErrorCodeExtension.cs | 30 | ErrorCodeExtension | CreateValidateTable | 3 | 3 | 13 | 2 | 0 | 58.4 |
| src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs | 114 | DefaultErrorMessageProvider | GetMessage | 2 | 4 | 8 | 1 | 2 | 62.6 |
| src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs | 94 | DefaultErrorMessageProvider | MergeTemplates | 2 | 3 | 6 | 1 | 2 | 66.1 |
| src/Nantuc.Diagnostics/ErrorCodeExtension.cs | 56 | ErrorCodeExtension. | AsText | 1 | 51 | 52 | 1 | 0 | 32.0 |
| src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs | 109 | DefaultErrorMessageProvider | TryGetTemplate | 1 | 2 | 1 | 1 | 1 | 88.4 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 15 | DiagnosticData | Of | 1 | 2 | 1 | 1 | 1 | 90.7 |
| src/Nantuc.Diagnostics/ErrorCodeExtension.cs | 115 | ErrorCodeExtension. | IsValid | 0 | 10 | 6 | 0 | 0 | 66.9 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 22 | DiagnosticData | Of | 0 | 3 | 1 | 0 | 1 | 88.4 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 11 | DiagnosticData | DiagnosticData.ctor | 0 | 2 | 1 | 0 | 1 | 90.1 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 17 | DiagnosticData | Of | 0 | 2 | 1 | 0 | 1 | 92.3 |
| src/Nantuc.Diagnostics/CodeException.cs | 17 | CodeException | NumericCode | 0 | 1 | 1 | 0 | 0 | 95.1 |
| src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs | 78 | DefaultErrorMessageProvider | DefaultTemplates | 0 | 1 | 1 | 0 | 0 | 97.8 |
| src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs | 83 | DefaultErrorMessageProvider | Templates | 0 | 1 | 1 | 0 | 0 | 97.8 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 13 | DiagnosticData | ToString | 0 | 1 | 1 | 0 | 0 | 97.8 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 19 | DiagnosticData | Of | 0 | 1 | 1 | 0 | 1 | 89.8 |
| src/Nantuc.Diagnostics/ErrorCodeExtension.cs | 22 | ErrorCodeExtension | CommonRange | 0 | 1 | 1 | 0 | 0 | 95.1 |
| src/Nantuc.Diagnostics/ErrorCodeExtension.cs | 23 | ErrorCodeExtension | LexerRange | 0 | 1 | 1 | 0 | 0 | 95.1 |
| src/Nantuc.Diagnostics/ErrorCodeExtension.cs | 24 | ErrorCodeExtension | ParserRange | 0 | 1 | 1 | 0 | 0 | 95.1 |
| src/Nantuc.Diagnostics/ErrorCodeExtension.cs | 25 | ErrorCodeExtension | CodeGenRange | 0 | 1 | 1 | 0 | 0 | 95.1 |
| src/Nantuc.Diagnostics/ErrorCodeExtension.cs | 26 | ErrorCodeExtension | AsmRange | 0 | 1 | 1 | 0 | 0 | 95.1 |

