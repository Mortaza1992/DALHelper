namespace DALHelper.SourceGenerator.Model;

/// <summary>
/// A 1-to-1 nested object living on the SAME row/result-set as its container
/// (e.g. <c>clsUser.PersonalInfo</c>). Never needs its own PK/FK or a separate result set.
/// </summary>
public sealed record clsCompositionPropertyPlan(
    string PropertyName,
    string ClrTypeName,
    clsEntityMappingPlan NestedPlan);
