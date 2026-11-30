namespace Dowel.Generator.Definitions;

// The types the generator recognises by name: the ones the Dowel package declares, and the few framework types the
// generated code is written against.
internal static class KnownTypes
{
    public const string Namespace = "Dowel";

    public const string GeneratedRepositoryAttribute = "Dowel.GeneratedRepositoryAttribute";

    public const string GeneratedRepositoryName = "GeneratedRepository";

    public const string AlternateKeyName = "AlternateKey";

    public const string MapColumnAttribute = "Dowel.MapColumnAttribute";

    public const string MapColumnName = "MapColumn";

    public const string AlternateKeyAttribute = "Dowel.AlternateKeyAttribute";

    public const string NotWrittenAttribute = "Dowel.NotWrittenAttribute";

    public const string SetOnSaveAttribute = "Dowel.SetOnSaveAttribute";

    public const string SetOnSaveName = "SetOnSave";

    public const string GenerateFilterAttribute = "Dowel.GenerateFilterAttribute";

    public const string GenerateFilterName = "GenerateFilter";

    public const string Optional = "Dowel.Optional`1";

    public const string SortOrder = "Dowel.SortOrder`1";

    public const string ValueRange = "Dowel.ValueRange`1";

    public const string PagedRequest = "Dowel.IPagedRequest";

    public const string DateTimeOffset = "System.DateTimeOffset";

    public const string DateOnly = "System.DateOnly";

    public const string TimeOnly = "System.TimeOnly";

    public const string TimeSpan = "System.TimeSpan";

    public const string NotWrittenName = "NotWritten";

    public const string KeyProperty = "Key";

    public const string VersionProperty = "Version";

    public const string KeyAttribute = "System.ComponentModel.DataAnnotations.KeyAttribute";

    public const string PrimaryKeyAttribute = "Microsoft.EntityFrameworkCore.PrimaryKeyAttribute";

    public const string ConcurrencyCheckAttribute = "System.ComponentModel.DataAnnotations.ConcurrencyCheckAttribute";

    public const string TimestampAttribute = "System.ComponentModel.DataAnnotations.TimestampAttribute";

    public const string RequiredAttribute = "System.ComponentModel.DataAnnotations.RequiredAttribute";

    public const string NotMappedAttribute = "System.ComponentModel.DataAnnotations.Schema.NotMappedAttribute";

    public const string DatabaseGeneratedAttribute = "System.ComponentModel.DataAnnotations.Schema.DatabaseGeneratedAttribute";

    public const int DatabaseGeneratedOptionNone = 0;

    public const string DbContext = "Microsoft.EntityFrameworkCore.DbContext";

    public const string ServiceCollection = "Microsoft.Extensions.DependencyInjection.IServiceCollection";

    public const string Guid = "System.Guid";

    public const string List = "System.Collections.Generic.List`1";
}
