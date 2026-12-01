; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
EDAL001 | DALHelper.MapperGeneration | Error | Repository decorated with clsGenerateMapper must be declared partial
EDAL002 | DALHelper.MapperGeneration | Error | Primary key for a mapped entity could not be resolved by attribute or convention
EDAL003 | DALHelper.MapperGeneration | Error | Foreign key linking a child entity to its parent could not be resolved by attribute or convention
EDAL004 | DALHelper.MapperGeneration | Warning | Property type is not supported by the mapper generator
