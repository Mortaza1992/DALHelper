using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using DALHelper.SourceGenerator.Model;

namespace DALHelper.SourceGenerator.Analysis;

/// <summary>
/// Walks an entity type's public settable properties and builds an <see cref="clsEntityMappingPlan"/>:
/// classifies each property as scalar, 1-to-1 composition, or 1-to-many collection, and
/// resolves primary/foreign keys using the attribute-first, convention-fallback rules
/// documented on <c>clsMapKeyAttribute</c> / <c>clsMapForeignKeyAttribute</c>.
/// </summary>
/// <remarks>
/// Deliberately two-pass: pass 1 collects every scalar property (and, from it, resolves
/// this type's own primary-key <em>candidate</em>, honoring <c>[clsMapKey]</c>) before pass 2
/// processes any composition or collection property. A type's own primary key must be
/// fully known - attribute included - before any of its <c>List&lt;T&gt;</c> properties are
/// processed, because <see cref="BuildCollectionPlan"/> needs it to resolve the element
/// type's foreign key (rule #2 in <see cref="ResolveForeignKey"/>). An earlier, single-pass
/// version of this method re-derived a "cheap" approximation of the container's key from
/// scratch inside <see cref="BuildCollectionPlan"/> instead of reusing this resolution, and
/// that approximation didn't check <c>[clsMapKey]</c> at all - producing an incorrect
/// "unresolved container key" diagnostic (EDAL003) for any container whose own key needed
/// the attribute. Resolving the candidate exactly once, up front, and threading it through
/// is what avoids that class of bug entirely rather than just patching the one case.
/// </remarks>
internal static class clsEntityGraphAnalyzer
{
    private const string MapKeyAttributeFullName = "DALHelper.Abstractions.clsMapKeyAttribute";
    private const string MapForeignKeyAttributeFullName = "DALHelper.Abstractions.clsMapForeignKeyAttribute";
    private const string MapIgnoreAttributeFullName = "DALHelper.Abstractions.clsMapIgnoreAttribute";

    /// <summary>One accessible, mapped scalar property found directly on a type, kept only during analysis.</summary>
    private sealed class clsScalarCandidate
    {
        public clsScalarCandidate(string name, string clrTypeName, bool isReferenceOrNullable, bool hasMapKey, bool hasMapForeignKey)
        {
            Name = name;
            ClrTypeName = clrTypeName;
            IsReferenceOrNullable = isReferenceOrNullable;
            HasMapKey = hasMapKey;
            HasMapForeignKey = hasMapForeignKey;
        }

        public string Name { get; }
        public string ClrTypeName { get; }
        public bool IsReferenceOrNullable { get; }
        public bool HasMapKey { get; }
        public bool HasMapForeignKey { get; }
    }

    /// <param name="primaryKeyRequiredExternally">
    /// True when the caller is building this plan because the type is used as a
    /// <c>List&lt;T&gt;</c> element somewhere - such types always need a resolvable primary
    /// key so the JOIN-strategy row loop can de-duplicate fan-out rows, even if the type
    /// itself is a hierarchy leaf with no children of its own.
    /// </param>
    public static clsEntityMappingPlan? BuildPlan(
        ITypeSymbol typeSymbol,
        List<DiagnosticInfo> diagnostics,
        HashSet<ITypeSymbol> visiting,
        bool primaryKeyRequiredExternally = false)
    {
        if (typeSymbol is not INamedTypeSymbol namedType || typeSymbol.TypeKind != TypeKind.Class)
            return null;

        // Guard against accidental reference cycles in the POCO graph (e.g. clsParent -> clsChild -> clsParent).
        if (!visiting.Add(namedType))
            return null;

        try
        {
            var properties = namedType
                .GetMembers()
                .OfType<IPropertySymbol>()
                .Where(p =>
                    p.DeclaredAccessibility == Accessibility.Public &&
                    !p.IsStatic &&
                    !p.IsIndexer &&
                    p.GetMethod is not null &&
                    (p.SetMethod is not null) &&
                    !HasAttribute(p, MapIgnoreAttributeFullName))
                .ToArray();

            // ---- Pass 1: every scalar property, regardless of where it's declared relative
            // to any List<> property - this is what BuildCollectionPlan needs fully formed
            // (attributes included) before pass 2 touches a single collection. ----
            var scalarCandidates = new List<clsScalarCandidate>();
            foreach (var property in properties)
            {
                if (IsScalarLikeType(property.Type))
                {
                    scalarCandidates.Add(new clsScalarCandidate(
                        name: property.Name,
                        clrTypeName: property.Type.ToDisplayString(),
                        isReferenceOrNullable: property.Type.IsReferenceType || property.Type.NullableAnnotation == NullableAnnotation.Annotated,
                        hasMapKey: HasAttribute(property, MapKeyAttributeFullName),
                        hasMapForeignKey: HasAttribute(property, MapForeignKeyAttributeFullName)));
                }
            }

            // This type's own key candidate, fully resolved (attribute included) - the
            // single source of truth every collection/FK resolution below reuses. No
            // diagnostic is reported yet: whether it's actually *required* depends on
            // whether pass 2 finds any List<> property, which we don't know until it runs.
            var (pkNameCandidate, pkClrTypeCandidate) = ResolvePrimaryKeyCandidate(namedType, scalarCandidates);

            // ---- Pass 2: compositions and collections, now that pkNameCandidate is final. ----
            var compositions = new List<clsCompositionPropertyPlan>();
            var collections = new List<clsCollectionPropertyPlan>();

            foreach (var property in properties)
            {
                var propertyType = property.Type;

                if (TryGetCollectionElementType(propertyType, out var elementType))
                {
                    var elementPlan = BuildPlan(elementType, diagnostics, visiting, primaryKeyRequiredExternally: true);
                    if (elementPlan is null)
                        continue;

                    collections.Add(BuildCollectionPlan(namedType, pkNameCandidate, property, (INamedTypeSymbol)elementType, elementPlan, diagnostics));
                }
                else if (IsScalarLikeType(propertyType))
                {
                    // Already captured in pass 1.
                }
                else if (propertyType.TypeKind == TypeKind.Class && propertyType.SpecialType == SpecialType.None)
                {
                    var nestedPlan = BuildPlan(propertyType, diagnostics, visiting, primaryKeyRequiredExternally: false);
                    if (nestedPlan is not null)
                    {
                        compositions.Add(new clsCompositionPropertyPlan(property.Name, propertyType.ToDisplayString(), nestedPlan));
                    }
                }
                // Anything else (interfaces, delegates, unsupported generics, ...) is silently
                // skipped rather than hard-failing the whole generator; EDAL004 is reserved for
                // cases a future version chooses to actively flag.
            }

            var needsPrimaryKey = collections.Count > 0 || primaryKeyRequiredExternally;
            if (needsPrimaryKey && pkNameCandidate is null)
            {
                diagnostics.Add(CreateDiagnostic(clsDiagnosticDescriptors.AmbiguousOrMissingPrimaryKey, namedType, new[] { namedType.Name }));
            }

            var scalarPlans = scalarCandidates
                .Select(c => new ScalarPropertyPlan(c.Name, c.Name, c.ClrTypeName, c.IsReferenceOrNullable))
                .ToArray();

            return new clsEntityMappingPlan(
                FullyQualifiedTypeName: namedType.ToDisplayString(),
                SimpleTypeName: namedType.Name,
                ScalarProperties: new EquatableArray<ScalarPropertyPlan>(scalarPlans),
                Compositions: new EquatableArray<clsCompositionPropertyPlan>(compositions),
                Collections: new EquatableArray<clsCollectionPropertyPlan>(collections),
                PrimaryKeyPropertyName: pkNameCandidate,
                PrimaryKeyClrTypeName: pkClrTypeCandidate);
        }
        finally
        {
            visiting.Remove(namedType);
        }
    }

    private static clsCollectionPropertyPlan BuildCollectionPlan(
        INamedTypeSymbol containerType,
        string? containerPrimaryKeyName,
        IPropertySymbol collectionProperty,
        INamedTypeSymbol elementType,
        clsEntityMappingPlan elementPlan,
        List<DiagnosticInfo> diagnostics)
    {
        var childScalarCandidates = elementType
            .GetMembers()
            .OfType<IPropertySymbol>()
            .Where(p =>
                p.DeclaredAccessibility == Accessibility.Public && !p.IsStatic && !p.IsIndexer &&
                p.GetMethod is not null && p.SetMethod is not null &&
                !HasAttribute(p, MapIgnoreAttributeFullName) &&
                IsScalarLikeType(p.Type))
            .Select(p => new clsScalarCandidate(
                name: p.Name,
                clrTypeName: p.Type.ToDisplayString(),
                isReferenceOrNullable: p.Type.IsReferenceType,
                hasMapKey: HasAttribute(p, MapKeyAttributeFullName),
                hasMapForeignKey: HasAttribute(p, MapForeignKeyAttributeFullName)))
            .ToList();

        var (fkName, fkClrType) = ResolveForeignKey(containerType, containerPrimaryKeyName, elementType, childScalarCandidates, diagnostics);

        return new clsCollectionPropertyPlan(
            PropertyName: collectionProperty.Name,
            ElementClrTypeName: elementType.ToDisplayString(),
            ForeignKeyPropertyName: fkName ?? "Id",
            ForeignKeyClrTypeName: fkClrType ?? "int",
            ElementPlan: elementPlan);
    }

    /// <summary>
    /// Resolves a type's own primary-key candidate: <c>[clsMapKey]</c> first, then the naming
    /// conventions documented on <c>clsMapKeyAttribute</c>. Reports no diagnostic itself - the
    /// caller decides whether the absence of a candidate is actually an error, since that
    /// depends on information (whether the type has any <c>List&lt;T&gt;</c> property) not
    /// yet known at the point this must run.
    /// </summary>
    private static (string? Name, string? ClrType) ResolvePrimaryKeyCandidate(
        INamedTypeSymbol type,
        List<clsScalarCandidate> scalarCandidates)
    {
        var explicitKey = scalarCandidates.FirstOrDefault(c => c.HasMapKey);
        if (explicitKey is not null) return (explicitKey.Name, explicitKey.ClrTypeName);

        var bareId = scalarCandidates.FirstOrDefault(c => c.Name == "Id");
        if (bareId is not null) return (bareId.Name, bareId.ClrTypeName);

        var typedIdName = GetConventionBaseName(type) + "Id";
        var typedId = scalarCandidates.FirstOrDefault(c => c.Name == typedIdName);
        if (typedId is not null) return (typedId.Name, typedId.ClrTypeName);

        var idSuffixCandidates = scalarCandidates.Where(c => c.Name.EndsWith("Id", StringComparison.Ordinal)).ToList();
        if (idSuffixCandidates.Count == 1) return (idSuffixCandidates[0].Name, idSuffixCandidates[0].ClrTypeName);

        return (null, null);
    }

    private static (string? Name, string? ClrType) ResolveForeignKey(
        INamedTypeSymbol containerType,
        string? containerPrimaryKeyName,
        INamedTypeSymbol childType,
        List<clsScalarCandidate> childScalarCandidates,
        List<DiagnosticInfo> diagnostics)
    {
        var explicitFk = childScalarCandidates.FirstOrDefault(c => c.HasMapForeignKey);
        if (explicitFk is not null) return (explicitFk.Name, explicitFk.ClrTypeName);

        var byContainerNameKey = GetConventionBaseName(containerType) + "Id";
        var byContainerName = childScalarCandidates.FirstOrDefault(c => c.Name == byContainerNameKey);
        if (byContainerName is not null) return (byContainerName.Name, byContainerName.ClrTypeName);

        if (containerPrimaryKeyName is not null)
        {
            var byContainerPk = childScalarCandidates.FirstOrDefault(c => c.Name == containerPrimaryKeyName);
            if (byContainerPk is not null) return (byContainerPk.Name, byContainerPk.ClrTypeName);
        }

        diagnostics.Add(CreateDiagnostic(
            clsDiagnosticDescriptors.AmbiguousOrMissingForeignKey,
            childType,
            new[] { childType.Name, containerType.Name, containerPrimaryKeyName ?? "<unresolved container key>" }));

        return (null, null);
    }

    /// <summary>
    /// اصطلاح اسم النوع متبوع بآي دي يحتاج الاسم الحقيقي للنوع وليس المعرف المصرح به حرفيا
    /// مشروع يسبق كل كلاس بمقطع مثل كلس أو ابس سيرى النوع كلسأوردر مثلا فيحسب الاصطلاح كلسأوردرآيدي بدل أوردرآيدي مما يكسر المطابقة بصمت
    /// حذف بادئات معروفة قصيرة هنا هو ما يبقي المطابقة بالاصطلاح شغالة لمشروع يستخدم هذا الأسلوب بدون أي أثر على مشروع لا يستخدمه
    /// </summary>
    private static string GetConventionBaseName(INamedTypeSymbol type)
    {
        var name = type.Name;
        foreach (var prefix in new[] { "cls", "abs" })
        {
            if (name.Length > prefix.Length && name.StartsWith(prefix, StringComparison.Ordinal) && char.IsUpper(name[prefix.Length]))
            {
                return name.Substring(prefix.Length);
            }
        }
        return name;
    }

    private static bool HasAttribute(ISymbol symbol, string fullyQualifiedAttributeName) =>
        symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == fullyQualifiedAttributeName);

    private static bool TryGetCollectionElementType(ITypeSymbol propertyType, out ITypeSymbol elementType)
    {
        elementType = null!;

        if (propertyType.SpecialType == SpecialType.System_String)
            return false;

        if (propertyType is INamedTypeSymbol { IsGenericType: true } namedType)
        {
            var originalDefinition = namedType.OriginalDefinition;
            var ns = originalDefinition.ContainingNamespace?.ToDisplayString();
            var metadataName = originalDefinition.MetadataName;

            if (ns == "System.Collections.Generic" &&
                metadataName is "List`1" or "IList`1" or "ICollection`1" or "IEnumerable`1" or "IReadOnlyList`1" or "IReadOnlyCollection`1")
            {
                elementType = namedType.TypeArguments[0];
                return elementType.TypeKind == TypeKind.Class;
            }
        }

        foreach (var iface in propertyType.AllInterfaces)
        {
            if (!iface.IsGenericType) continue;
            var originalDefinition = iface.OriginalDefinition;
            if (originalDefinition.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic" &&
                originalDefinition.MetadataName == "IEnumerable`1")
            {
                var candidate = iface.TypeArguments[0];
                if (candidate.TypeKind == TypeKind.Class)
                {
                    elementType = candidate;
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsScalarLikeType(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullableType)
        {
            type = nullableType.TypeArguments[0];
        }

        if (type.TypeKind == TypeKind.Enum)
            return true;

        switch (type.SpecialType)
        {
            case SpecialType.System_Boolean:
            case SpecialType.System_Byte:
            case SpecialType.System_SByte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_Single:
            case SpecialType.System_Double:
            case SpecialType.System_Decimal:
            case SpecialType.System_Char:
            case SpecialType.System_String:
            case SpecialType.System_DateTime:
                return true;
        }

        var fullName = type.ToDisplayString();
        return fullName is "System.DateTimeOffset" or "System.Guid" or "System.TimeSpan" or "byte[]";
    }

    private static DiagnosticInfo CreateDiagnostic(Microsoft.CodeAnalysis.DiagnosticDescriptor descriptor, ITypeSymbol type, string[] args)
    {
        var location = type.Locations.FirstOrDefault(l => l.IsInSource);
        string? filePath = null;
        var line = 0;

        if (location is not null)
        {
            var lineSpan = location.GetLineSpan();
            filePath = lineSpan.Path;
            line = lineSpan.StartLinePosition.Line;
        }

        return new DiagnosticInfo(descriptor.Id, new EquatableArray<string>(args), filePath, line);
    }
}
