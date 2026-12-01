namespace DALHelper.SourceGenerator.Model;

/// <summary>
/// One <c>[clsGenerateMapper]</c>-decorated repository class, plus every distinct root
/// entity type discovered at its executer call sites. This is the unit the
/// incremental pipeline collects and diagnostics are attached to; mapper source itself is
/// keyed and de-duplicated per <see cref="clsEntityMappingPlan"/>, not per repository, since
/// two repositories can legitimately query the same entity type.
/// </summary>
public sealed record clsRepositoryMapperRequest(
    string RepositoryFullyQualifiedName,
    EquatableArray<clsEntityMappingPlan> RequestedEntities,
    EquatableArray<DiagnosticInfo> Diagnostics);
