using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Dowel.Generator.Definitions;

namespace Dowel.Generator.Analysis;

// Reads what a [GeneratedRepository] class declares about itself, its entity, its DbContext parameter, the storage
// actions it lists and their contract, and says why the class cannot be generated at all when that is so.
internal static class RepositoryDeclarations
{
    public static RepositoryDeclaration Read(INamedTypeSymbol repository, AttributeData attribute)
    {
        INamedTypeSymbol[] requested = [.. repository.AllInterfaces.Where(StorageActions.IsAction).OrderBy(StorageActions.Kind).ThenBy(Symbols.Qualified, StringComparer.Ordinal)];
        return new RepositoryDeclaration(
            attribute,
            attribute.ConstructorArguments.Length == 1 ? attribute.ConstructorArguments[0].Value as ITypeSymbol : null,
            FindContextParameter(repository),
            requested,
            [.. requested.Select(action => action.TypeArguments[0]).Distinct<ITypeSymbol>(SymbolEqualityComparer.Default)]);
    }

    public static string? WhyInvalid(INamedTypeSymbol repository, ClassDeclarationSyntax declaration, RepositoryDeclaration declared)
    {
        if (repository.ContainingType is not null)
        {
            return "it is nested in another type";
        }

        if (repository.IsGenericType)
        {
            return "it is generic";
        }

        if (!declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            return "it is not partial";
        }

        return WhyDeclarationIsIncomplete(declared);
    }

    private static string? WhyDeclarationIsIncomplete(RepositoryDeclaration declared)
    {
        if (declared.Entity is null)
        {
            return "its attribute names no entity type";
        }

        if (declared.ContextName is null)
        {
            return "its primary constructor takes no DbContext";
        }

        if (declared.Requested.Length == 0)
        {
            return "it implements no storage action interface";
        }

        return declared.Contracts is [INamedTypeSymbol] ? null : "its actions must all return the same contract class";
    }

    private static string? FindContextParameter(INamedTypeSymbol repository)
    {
        IMethodSymbol? primary = repository.InstanceConstructors.FirstOrDefault(
            constructor => constructor.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() is ClassDeclarationSyntax));
        return primary?.Parameters.FirstOrDefault(parameter => Symbols.InheritsFrom(parameter.Type, KnownTypes.DbContext))?.Name;
    }
}

internal sealed record RepositoryDeclaration(
    AttributeData Attribute,
    ITypeSymbol? Entity,
    string? ContextName,
    INamedTypeSymbol[] Requested,
    ITypeSymbol[] Contracts);
