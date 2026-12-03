using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Dowel.Generator.Definitions;

namespace Dowel.Generator.Analysis;

// Reports a member of the hand-written half of the class whose name the generated half declares, on that member, so
// the clash is an error on the user's code and not a duplicate member inside the generated file. A partial ShapeQuery
// is the implementation of the hook the generated half declares, so it is allowed.
internal static class ReservedMembers
{
    public static void Report(RepositoryScope scope)
    {
        foreach (ISymbol member in scope.Repository.GetMembers().Where(member => !member.IsImplicitlyDeclared && GeneratedMembers.IsReserved(member.Name)))
        {
            if (!IsShapeQueryImplementation(member))
            {
                scope.Diagnostics.Add(member, Diagnostics.ReservedMemberName, Symbols.Named(scope.Repository), member.Name);
            }
        }
    }

    private static bool IsShapeQueryImplementation(ISymbol member)
    {
        return member is IMethodSymbol { Name: GeneratedMembers.ShapeQuery }
            && member.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() is MethodDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword));
    }
}
