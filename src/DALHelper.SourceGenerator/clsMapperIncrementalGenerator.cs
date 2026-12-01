using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using DALHelper.SourceGenerator.Analysis;
using DALHelper.SourceGenerator.Emission;
using DALHelper.SourceGenerator.Model;

namespace DALHelper.SourceGenerator;

/// <summary>
/// Entry point. For every class decorated with <c>[clsGenerateMapper]</c>: verifies it is
/// <c>partial</c>, scans its body for <c>IReadExecuter.Execute*Async&lt;T&gt;</c> call
/// sites to discover which entity types need mapping, builds a full
/// <see cref="clsEntityMappingPlan"/> for each (recursively, including nested compositions
/// and collections), and - once every requested entity across the *whole* compilation has
/// been collected and de-duplicated - emits one generated mapper file per distinct entity
/// type via <see cref="clsMapperSourceEmitter"/>.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class clsMapperIncrementalGenerator : IIncrementalGenerator
{
    private const string GenerateMapperAttributeFullName = "DALHelper.Abstractions.clsGenerateMapperAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var requests = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                GenerateMapperAttributeFullName,
                predicate: static (node, _) => node is ClassDeclarationSyntax,
                transform: static (ctx, ct) => Transform(ctx, ct))
            .Where(static request => request is not null)
            .Select(static (request, _) => request!);

        // Surface every diagnostic (EDAL001 not-partial, EDAL002 ambiguous PK, EDAL003
        // ambiguous FK) attached to each repository's analysis, independent of whether any
        // mapper source ends up being emitted.
        context.RegisterSourceOutput(requests, static (spc, request) =>
        {
            foreach (var diagnosticInfo in request.Diagnostics)
            {
                spc.ReportDiagnostic(ToDiagnostic(diagnosticInfo));
            }
        });

        // Two repositories can legitimately query the same entity type (e.g. both a
        // clsFamilyRepository and a ReportingRepository read clsGrandParent). Collect every
        // successfully-analyzed plan across the whole compilation and de-duplicate by
        // structural equality before emitting, so exactly one mapper - and exactly one
        // [ModuleInitializer] registration - exists per entity type, never a duplicate
        // "member already registered" style conflict.
        var distinctPlans = requests
            .SelectMany(static (request, _) => request.RequestedEntities)
            .Collect()
            .Select(static (plans, _) => Deduplicate(plans));

        context.RegisterSourceOutput(distinctPlans, static (spc, plans) =>
        {
            foreach (var plan in plans)
            {
                var (hintName, source) = clsMapperSourceEmitter.Emit(plan);
                spc.AddSource(hintName, source);
            }
        });
    }

    private static ImmutableArray<clsEntityMappingPlan> Deduplicate(ImmutableArray<clsEntityMappingPlan> plans)
    {
        if (plans.IsDefaultOrEmpty)
            return ImmutableArray<clsEntityMappingPlan>.Empty;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var builder = ImmutableArray.CreateBuilder<clsEntityMappingPlan>();

        foreach (var plan in plans)
        {
            if (seen.Add(plan.FullyQualifiedTypeName))
            {
                builder.Add(plan);
            }
        }

        return builder.ToImmutable();
    }

    private static clsRepositoryMapperRequest? Transform(GeneratorAttributeSyntaxContext ctx, CancellationToken cancellationToken)
    {
        if (ctx.TargetNode is not ClassDeclarationSyntax classDeclaration)
            return null;

        var repositoryDiagnostics = new List<DiagnosticInfo>();
        var repositoryName = ctx.TargetSymbol.ToDisplayString();

        if (!classDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            repositoryDiagnostics.Add(CreateDiagnostic(clsDiagnosticDescriptors.RepositoryMustBePartial, ctx.TargetSymbol, new[] { ctx.TargetSymbol.Name }));
            return new clsRepositoryMapperRequest(repositoryName, EquatableArray<clsEntityMappingPlan>.Empty, new EquatableArray<DiagnosticInfo>(repositoryDiagnostics));
        }

        var requestedTypes = clsInvocationScanner.FindRequestedEntityTypes(classDeclaration, ctx.SemanticModel, cancellationToken);
        var acceptedPlans = new List<clsEntityMappingPlan>();

        foreach (var typeSymbol in requestedTypes)
        {
            var typeDiagnostics = new List<DiagnosticInfo>();
            var visiting = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);

            var plan = clsEntityGraphAnalyzer.BuildPlan(typeSymbol, typeDiagnostics, visiting);

            // A type only gets a mapper emitted once it analyzes cleanly - if the PK/FK
            // convention is ambiguous anywhere in its graph, emitting the mapper anyway
            // would just bury the clear EDAL002/EDAL003 diagnostic under a second wave of
            // confusing raw C# compiler errors from the generated code referencing an
            // unresolved key type.
            if (plan is not null && typeDiagnostics.Count == 0)
            {
                acceptedPlans.Add(plan);
            }
            else
            {
                repositoryDiagnostics.AddRange(typeDiagnostics);
            }
        }

        return new clsRepositoryMapperRequest(
            repositoryName,
            new EquatableArray<clsEntityMappingPlan>(acceptedPlans),
            new EquatableArray<DiagnosticInfo>(repositoryDiagnostics));
    }

    private static DiagnosticInfo CreateDiagnostic(DiagnosticDescriptor descriptor, ISymbol symbol, string[] args)
    {
        var location = symbol.Locations.FirstOrDefault(l => l.IsInSource);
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

    private static Diagnostic ToDiagnostic(DiagnosticInfo info)
    {
        var descriptor = clsDiagnosticDescriptors.All[info.DescriptorId];

        var location = info.FilePath is null
            ? Location.None
            : Location.Create(
                info.FilePath,
                default,
                new LinePositionSpan(new LinePosition(info.LineNumber, 0), new LinePosition(info.LineNumber, 0)));

        return Diagnostic.Create(descriptor, location, info.MessageArgs.ToArray());
    }
}
