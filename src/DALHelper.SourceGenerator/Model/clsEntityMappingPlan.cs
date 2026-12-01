using System.Linq;

namespace DALHelper.SourceGenerator.Model;

/// <summary>
/// The fully-resolved, compiler-friendly (no ISymbol/SyntaxNode) description of one
/// entity type's shape, built once by <c>clsEntityGraphAnalyzer</c> and then only ever read
/// by <c>clsMapperSourceEmitter</c>. Recursive: <see cref="Compositions"/> and
/// <see cref="Collections"/> each carry their own nested <see cref="clsEntityMappingPlan"/>.
/// </summary>
public sealed record clsEntityMappingPlan(
    string FullyQualifiedTypeName,
    string SimpleTypeName,
    EquatableArray<ScalarPropertyPlan> ScalarProperties,
    EquatableArray<clsCompositionPropertyPlan> Compositions,
    EquatableArray<clsCollectionPropertyPlan> Collections,
    string? PrimaryKeyPropertyName,
    string? PrimaryKeyClrTypeName)
{
    public bool HasAnyCollections => Collections.Count > 0 || Compositions.Any(c => c.NestedPlan.HasAnyCollections);
}
