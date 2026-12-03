using System;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Recognises the Dowel storage action interfaces by metadata name and reads what their type arguments are: the
// contract first, then the key, the values or the filter, and for the update the values and the version. ShapeOf
// has one row for each interface, which says which key it looks rows up by and where its values type is.
internal static class StorageActions
{
    private const int FirstArgumentAfterContract = 1;

    private const int ArgumentAfterKey = 2;

    private const int VersionArgument = 3;

    public static bool IsAction(INamedTypeSymbol contract)
    {
        return ShapeOf(contract.MetadataName) is not null && contract.ContainingNamespace.ToDisplayString() == KnownTypes.Namespace;
    }

    public static ActionKind Kind(INamedTypeSymbol action)
    {
        return Shape(action).Kind;
    }

    public static KeyNeed KeyNeedOf(INamedTypeSymbol action)
    {
        return Shape(action).Key;
    }

    public static bool ReadsProjection(INamedTypeSymbol action)
    {
        return Kind(action) is ActionKind.GetById or ActionKind.GetByIds or ActionKind.GetByAlternateKey or ActionKind.GetPage or ActionKind.GetFilteredPage or ActionKind.Add;
    }

    public static bool AssignsAnExistingRow(INamedTypeSymbol action)
    {
        return Kind(action) is ActionKind.UpdateById or ActionKind.UpsertByAlternateKey;
    }

    public static int RegistrationOrder(INamedTypeSymbol contract)
    {
        return IsAction(contract) ? (int)Kind(contract) : -1;
    }

    public static ITypeSymbol KeyOf(INamedTypeSymbol action)
    {
        return action.TypeArguments[FirstArgumentAfterContract];
    }

    public static ITypeSymbol VersionOf(INamedTypeSymbol action)
    {
        return action.TypeArguments[VersionArgument];
    }

    public static ITypeSymbol? ValuesOf(INamedTypeSymbol action)
    {
        return Shape(action).ValuesArgument is { } position ? action.TypeArguments[position] : null;
    }

    public static ITypeSymbol? FilterOf(INamedTypeSymbol action)
    {
        return Kind(action) is ActionKind.GetFilteredPage or ActionKind.CountFiltered ? action.TypeArguments[FirstArgumentAfterContract] : null;
    }

    public static ActionModel ToModel(INamedTypeSymbol action)
    {
        string argument = action.TypeArguments.Length > FirstArgumentAfterContract ? Symbols.Qualified(action.TypeArguments[FirstArgumentAfterContract]) : string.Empty;
        string values = ValuesOf(action) is { } written ? Symbols.QualifiedWithoutAnnotation(written) : string.Empty;
        string version = Kind(action) == ActionKind.UpdateById ? Symbols.Qualified(VersionOf(action)) : string.Empty;
        return new ActionModel(Kind(action), Symbols.Qualified(action), argument, values, version);
    }

    private static ActionShape Shape(INamedTypeSymbol action)
    {
        return ShapeOf(action.MetadataName)
            ?? throw new ArgumentException($"'{action.MetadataName}' is not a storage action interface.", nameof(action));
    }

    private static ActionShape? ShapeOf(string metadataName)
    {
        return metadataName switch
        {
            "IGetById`2" => new ActionShape(ActionKind.GetById, KeyNeed.PrimaryKey),
            "IGetByIds`2" => new ActionShape(ActionKind.GetByIds, KeyNeed.PrimaryKey),
            "IExistsById`2" => new ActionShape(ActionKind.ExistsById, KeyNeed.PrimaryKey),
            "IGetByAlternateKey`2" => new ActionShape(ActionKind.GetByAlternateKey, KeyNeed.AlternateKey),
            "IGetPage`1" => new ActionShape(ActionKind.GetPage, KeyNeed.PrimaryKeyToOrderBy),
            "IGetFilteredPage`2" => new ActionShape(ActionKind.GetFilteredPage, KeyNeed.PrimaryKeyToOrderBy),
            "ICountFiltered`2" => new ActionShape(ActionKind.CountFiltered, KeyNeed.None),
            "IAdd`2" => new ActionShape(ActionKind.Add, KeyNeed.None, FirstArgumentAfterContract),
            "IUpdateById`4" => new ActionShape(ActionKind.UpdateById, KeyNeed.PrimaryKeyAndVersion, ArgumentAfterKey),
            "IDeleteById`2" => new ActionShape(ActionKind.DeleteById, KeyNeed.PrimaryKey),
            "IUpsertByAlternateKey`3" => new ActionShape(ActionKind.UpsertByAlternateKey, KeyNeed.AlternateKey, ArgumentAfterKey),
            "IDeleteByAlternateKey`2" => new ActionShape(ActionKind.DeleteByAlternateKey, KeyNeed.AlternateKey),
            _ => null,
        };
    }

    private readonly record struct ActionShape(ActionKind Kind, KeyNeed Key, int? ValuesArgument = null);
}

// The key an action looks rows up by, which the entity must have for the action to be generated. A page needs the
// primary key only to order by, so its type is not compared with a type argument.
internal enum KeyNeed
{
    None,
    PrimaryKeyToOrderBy,
    PrimaryKey,
    PrimaryKeyAndVersion,
    AlternateKey,
}
