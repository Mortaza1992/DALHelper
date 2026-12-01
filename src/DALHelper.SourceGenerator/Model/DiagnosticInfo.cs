namespace DALHelper.SourceGenerator.Model;

/// <summary>
/// A compiler-agnostic snapshot of a diagnostic to raise later, captured during analysis
/// (which runs off the symbol graph) so the cached pipeline model never has to hold a
/// <c>Microsoft.CodeAnalysis.Location</c> (no useful value-equality) or a
/// <c>DiagnosticDescriptor</c> (analysis-time construct). <see cref="DescriptorId"/> is
/// looked back up against <c>Analysis.clsDiagnosticDescriptors.All</c> when the real
/// <c>Diagnostic</c> is created for <c>context.ReportDiagnostic</c>.
/// </summary>
public readonly record struct DiagnosticInfo(
    string DescriptorId,
    EquatableArray<string> MessageArgs,
    string? FilePath,
    int LineNumber);
