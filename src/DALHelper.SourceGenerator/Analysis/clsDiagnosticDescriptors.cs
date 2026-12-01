using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace DALHelper.SourceGenerator.Analysis;

internal static class clsDiagnosticDescriptors
{
    public static readonly DiagnosticDescriptor RepositoryMustBePartial = new(
        id: "EDAL001",
        title: "GenerateMapper class must be partial",
        messageFormat: "Class '{0}' is decorated with [clsGenerateMapper] but is not declared 'partial'",
        category: "DALHelper.MapperGeneration",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor AmbiguousOrMissingPrimaryKey = new(
        id: "EDAL002",
        title: "Cannot resolve a primary key for a mapped entity",
        messageFormat: "Type '{0}' has a List<> composition and needs a primary key to group child rows under, " +
                        "but none could be inferred by convention ('Id', '{0}Id', or a single property ending in 'Id'). " +
                        "Add [clsMapKey] to the intended property.",
        category: "DALHelper.MapperGeneration",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor AmbiguousOrMissingForeignKey = new(
        id: "EDAL003",
        title: "Cannot resolve a foreign key linking a child entity to its parent",
        messageFormat: "Type '{0}' is used as a List<> element of '{1}' but no property on '{0}' matches the " +
                        "convention ('{1}Id' or '{2}'). Add [clsMapForeignKey] to the intended property on '{0}'.",
        category: "DALHelper.MapperGeneration",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedPropertyType = new(
        id: "EDAL004",
        title: "Property type is not supported by the mapper generator",
        messageFormat: "Property '{0}' on '{1}' has an unsupported type. Mark it with [clsMapIgnore] if it should not be mapped.",
        category: "DALHelper.MapperGeneration",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>Looked up by id when replaying a cached <c>DiagnosticInfo</c> back into a real <see cref="Diagnostic"/>.</summary>
    public static readonly IReadOnlyDictionary<string, DiagnosticDescriptor> All = new Dictionary<string, DiagnosticDescriptor>
    {
        [RepositoryMustBePartial.Id] = RepositoryMustBePartial,
        [AmbiguousOrMissingPrimaryKey.Id] = AmbiguousOrMissingPrimaryKey,
        [AmbiguousOrMissingForeignKey.Id] = AmbiguousOrMissingForeignKey,
        [UnsupportedPropertyType.Id] = UnsupportedPropertyType,
    };
}
