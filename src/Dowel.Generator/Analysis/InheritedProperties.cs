using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Dowel.Generator.Analysis;

// The readable properties generated code can name through a type, each name once. A class or struct is read up its
// base types. An interface is read with its base interfaces as C# looks a name up: a property an interface declares
// hides the one of that name in each interface it inherits, so a diamond or a redeclaration names one property, and a
// name that two interfaces neither of which inherits the other still both declare is ambiguous and left out.
internal sealed record InheritedProperties(IPropertySymbol[] Properties, AmbiguousProperty[] Ambiguous)
{
    public bool HasAmbiguous => Ambiguous.Length > 0;

    public static InheritedProperties Read(ITypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Interface)
        {
            return new InheritedProperties([.. Symbols.ReadableProperties(type)], []);
        }

        ITypeSymbol[] declaring = [type, .. type.AllInterfaces];
        List<IPropertySymbol> properties = [];
        List<AmbiguousProperty> ambiguous = [];
        foreach (IGrouping<string, IPropertySymbol> sameName in declaring.SelectMany(Symbols.ReadableProperties).GroupBy(property => property.Name, StringComparer.Ordinal))
        {
            IPropertySymbol[] visible = [.. sameName.Where(property => !sameName.Any(other => Hides(other, property)))];
            if (visible.Length == 1)
            {
                properties.Add(visible[0]);
            }
            else
            {
                ambiguous.Add(new AmbiguousProperty(sameName.Key, visible[0].ContainingType, visible[1].ContainingType));
            }
        }

        return new InheritedProperties([.. properties], [.. ambiguous]);
    }

    private static bool Hides(IPropertySymbol declared, IPropertySymbol inherited)
    {
        return declared.ContainingType.AllInterfaces.Contains(inherited.ContainingType, SymbolEqualityComparer.Default);
    }
}

// A property name two interfaces declare, neither inheriting the other, which a type inheriting both cannot read. The
// arguments are those of the DWL016 message on that type.
internal sealed record AmbiguousProperty(string Name, ITypeSymbol First, ITypeSymbol Second)
{
    public string[] Arguments(ITypeSymbol type)
    {
        return [Symbols.Named(type), Name, Symbols.Short(First), Symbols.Short(Second)];
    }
}
