namespace DALHelper.SourceGenerator.Model;

/// <summary>A leaf, directly-settable property mapped straight from one reader column.</summary>
public readonly record struct ScalarPropertyPlan(
    string PropertyName,
    string ColumnName,
    string ClrTypeName,
    bool IsReferenceOrNullable);
