using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;

namespace Dowel.Generator.Model;

internal enum ActionKind
{
    GetById,
    GetByIds,
    ExistsById,
    GetByAlternateKey,
    GetPage,
    GetFilteredPage,
    CountFiltered,
    Add,
    UpdateById,
    DeleteById,
    UpsertByAlternateKey,
    DeleteByAlternateKey,
}

// Everything the emitter needs for one repository class, as strings and flags only. No symbol is kept, so two runs
// that see the same declarations produce equal models and the generated file is reused.
internal sealed record RepositoryModel(
    string Namespace,
    string ClassName,
    string EntityType,
    string ContractType,
    string ContractName,
    string ContextName,
    string KeyProperty,
    string AlternateKeyProperty,
    bool AlternateKeyLacksEqualityOperator,
    string VersionProperty,
    EquatableArray<string> SetOnSave,
    ProjectionModel? Projection,
    bool HasRegistration,
    EquatableArray<ActionModel> Actions,
    EquatableArray<WriteModel> Writes,
    EquatableArray<string> Interfaces,
    EquatableArray<FilterModel> Filters)
{
    public string HintName => $"{HintStem}.g.cs";

    private string HintStem => Namespace.Length == 0 ? ClassName : $"{Namespace.Replace("@", string.Empty)}.{ClassName}";

    public string NumberedHintName(int number)
    {
        return $"{HintStem}.{number.ToString(CultureInfo.InvariantCulture)}.g.cs";
    }
}

// What reading one repository class found. The model goes to the emitter only when no diagnostic is an error, and
// it is compared apart from the diagnostics, so an edit that only moves a diagnostic does not write the file again.
// Pinned by EditThatOnlyMovesADiagnosticReusesTheGeneratedCode.
internal sealed record RepositoryAnalysis(RepositoryModel Model, EquatableArray<DiagnosticInfo> Diagnostics)
{
    public bool HasError => Diagnostics.Any(diagnostic => diagnostic.Descriptor.DefaultSeverity == DiagnosticSeverity.Error);
}

// ArgumentType is the key or the values the action's method takes first. ValuesType is set for the
// actions that write values, and VersionType for the update.
internal sealed record ActionModel(ActionKind Kind, string InterfaceType, string ArgumentType, string ValuesType, string VersionType);

// HasPlainValue is set when a value is not Optional, so an update always writes at least one column. ShortName is
// the values type as a message shows it.
internal sealed record WriteModel(string ValuesType, EquatableArray<WrittenValue> Values, bool HasPlainValue, string ShortName);

// IsOptional is set for a Dowel.Optional<T> property, which an update writes only when it is set. DropsNull is set
// when a reference value that can be null is written to a column that cannot.
internal sealed record WrittenValue(string Property, string Column, bool IsOptional, bool DropsNull);
