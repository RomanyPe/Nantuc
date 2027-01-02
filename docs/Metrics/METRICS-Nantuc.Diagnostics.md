# Code Metrics Report

Path: `src/Nantuc.Diagnostics/Nantuc.Diagnostics.csproj`

## Summary

| Metric | Value |
| --- | ---: |
| Members analysed | 42 |
| C# files | 8 |
| Total lines | 968 |
| C# classes | 4 |
| C# records | 2 |
| C# enums | 1 |
| Analysed LOC | 164 |
| Cognitive avg | 0.7 |
| Cognitive median | 0 |
| Cognitive p90 | 2 |
| Cognitive max | 9 |
| Cyclomatic avg | 3.3 |
| Cyclomatic median | 1 |
| Cyclomatic p90 | 4 |
| Cyclomatic max | 51 |
| MI avg | 85.3 |
| MI minimum | 32.0 |

Highest risk member: `SourceSpan.Combine` (cognitive 9, cyclomatic 12) — `SourceSpan.cs:123`
Lowest maintainability: `ErrorCodeExtension..AsText` (MI 32.0) — `ErrorCodeExtension.cs:56`

## Risk bands

| Band | Range | Members |
| --- | --- | ---: |
| Light | 0-5 | 40 |
| Moderate | 6-10 | 2 |
| High | 11-20 | 0 |
| Severe | 21+ | 0 |

## Members

Ranked by cognitive complexity, then cyclomatic complexity. Showing 20 of 42 member(s).

| File | Line | Type | Member | Cognitive | Cyclomatic | LinesOfCode | MaxNesting | Parameters | MaintainabilityIndex |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| src/Nantuc.Diagnostics/SourceSpan.cs | 123 | SourceSpan | Combine | 9 | 12 | 16 | 1 | 2 | 52.1 |
| src/Nantuc.Diagnostics/SourceSpan.cs | 149 | SourceSpan | ToString | 6 | 7 | 8 | 1 | 0 | 62.1 |
| src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs | 140 | DefaultErrorMessageProvider | GetMessage | 4 | 4 | 7 | 1 | 3 | 65.1 |
| src/Nantuc.Diagnostics/ErrorCodeExtension.cs | 30 | ErrorCodeExtension | CreateValidateTable | 3 | 3 | 13 | 2 | 0 | 58.4 |
| src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs | 114 | DefaultErrorMessageProvider | GetMessage | 2 | 4 | 8 | 1 | 2 | 62.6 |
| src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs | 94 | DefaultErrorMessageProvider | MergeTemplates | 2 | 3 | 6 | 1 | 2 | 66.1 |
| src/Nantuc.Diagnostics/ErrorCodeExtension.cs | 56 | ErrorCodeExtension. | AsText | 1 | 51 | 52 | 1 | 0 | 32.0 |
| src/Nantuc.Diagnostics/SourceSpan.cs | 97 | SourceSpan | HasValue | 1 | 4 | 5 | 0 | 0 | 71.5 |
| src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs | 109 | DefaultErrorMessageProvider | TryGetTemplate | 1 | 2 | 1 | 1 | 1 | 88.4 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 15 | DiagnosticData | Of | 1 | 2 | 1 | 1 | 1 | 90.7 |
| src/Nantuc.Diagnostics/IErrorMessageProvider.cs | 31 | IErrorMessageProvider | GetMessage | 1 | 1 | 1 | 0 | 3 | 93.5 |
| src/Nantuc.Diagnostics/ErrorCodeExtension.cs | 115 | ErrorCodeExtension. | IsValid | 0 | 10 | 6 | 0 | 0 | 66.9 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 22 | DiagnosticData | Of | 0 | 3 | 1 | 0 | 1 | 88.4 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 11 | DiagnosticData | DiagnosticData.ctor | 0 | 2 | 1 | 0 | 1 | 90.1 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 17 | DiagnosticData | Of | 0 | 2 | 1 | 0 | 1 | 92.3 |
| src/Nantuc.Diagnostics/CodeException.cs | 18 | CodeException | NumericCode | 0 | 1 | 1 | 0 | 0 | 95.1 |
| src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs | 78 | DefaultErrorMessageProvider | DefaultTemplates | 0 | 1 | 1 | 0 | 0 | 97.8 |
| src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs | 83 | DefaultErrorMessageProvider | Templates | 0 | 1 | 1 | 0 | 0 | 97.8 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 13 | DiagnosticData | ToString | 0 | 1 | 1 | 0 | 0 | 97.8 |
| src/Nantuc.Diagnostics/DiagnosticData.cs | 19 | DiagnosticData | Of | 0 | 1 | 1 | 0 | 1 | 89.8 |

