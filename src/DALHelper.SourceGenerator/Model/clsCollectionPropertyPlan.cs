namespace DALHelper.SourceGenerator.Model;

/// <summary>
/// A 1-to-many nested list (e.g. <c>clsCustomer.Orders</c>). Requires the container's
/// resolved primary key and the element type's resolved foreign key to group/de-duplicate
/// rows (JOIN strategy) or to stitch a separate result set onto its owner
/// (NextResult strategy).
/// </summary>
public sealed record clsCollectionPropertyPlan(
    string PropertyName,
    string ElementClrTypeName,
    string ForeignKeyPropertyName,
    string ForeignKeyClrTypeName,
    clsEntityMappingPlan ElementPlan);
