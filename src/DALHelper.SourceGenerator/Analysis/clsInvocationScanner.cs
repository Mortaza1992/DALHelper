using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DALHelper.SourceGenerator.Analysis;

/// <summary>
/// Scans a <c>[clsGenerateMapper]</c> repository class body for calls to
/// <c>IReadExecuter.ExecuteSingleAsync&lt;T&gt;</c>, <c>ExecuteListAsync&lt;T&gt;</c>,
/// <c>ExecuteMultiResultSetAsync&lt;T&gt;</c> and <c>ExecuteMultiResultSetListAsync&lt;T&gt;</c>,
/// returning the distinct set of entity types <c>T</c> that need a generated mapper. This
/// is what lets the generator work without any extra attribute per query - the repository
/// method bodies themselves are the source of truth for "which entities need mapping".
/// </summary>
internal static class clsInvocationScanner
{
    // IReadExecuter used to be split into a no-CommandType interface and a separate
    // CommandType-accepting IStoredProcedureReadExecuter (back when SQLite was the only
    // registered provider without stored-procedure support). Both were merged into a
    // single IReadExecuter once every currently-registered provider supported stored
    // procedures, so a call now only ever resolves to this one name - kept as a set
    // rather than a single string in case a similar split needs to come back one day.
    private static readonly HashSet<string> ReadExecuterInterfaceFullNames = new(StringComparer.Ordinal)
    {
        "DALHelper.Abstractions.IReadExecuter",
    };

    private static readonly HashSet<string> RelevantMethodNames = new(StringComparer.Ordinal)
    {
        "ExecuteSingleAsync",
        "ExecuteListAsync",
        "ExecuteMultiResultSetAsync",
        "ExecuteMultiResultSetListAsync",
    };

    public static List<ITypeSymbol> FindRequestedEntityTypes(
        ClassDeclarationSyntax classDeclaration,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var found = new List<ITypeSymbol>();
        var seen = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);

        foreach (var invocation in classDeclaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var methodName = ExtractInvokedMethodName(invocation.Expression);
            if (methodName is null || !RelevantMethodNames.Contains(methodName))
                continue;

            var symbolInfo = semanticModel.GetSymbolInfo(invocation, cancellationToken);
            if (symbolInfo.Symbol is not IMethodSymbol { IsGenericMethod: true } methodSymbol)
                continue;

            // Restrict to genuine IReadExecuter calls so a same-named, unrelated method
            // elsewhere in the file can never be mistaken for a mapper request.
            var containingTypeName = methodSymbol.ContainingType?.ToDisplayString();
            if (containingTypeName is null || !ReadExecuterInterfaceFullNames.Contains(containingTypeName))
                continue;

            if (methodSymbol.TypeArguments.Length != 1)
                continue;

            var entityType = methodSymbol.TypeArguments[0];
            if (entityType.TypeKind != TypeKind.Class)
                continue;

            if (seen.Add(entityType))
                found.Add(entityType);
        }

        return found;
    }

    private static string? ExtractInvokedMethodName(ExpressionSyntax expression) => expression switch
    {
        MemberAccessExpressionSyntax { Name: GenericNameSyntax generic } => generic.Identifier.Text,
        MemberAccessExpressionSyntax memberAccess => memberAccess.Name.Identifier.Text,
        GenericNameSyntax generic => generic.Identifier.Text,
        IdentifierNameSyntax identifier => identifier.Identifier.Text,
        _ => null,
    };
}
