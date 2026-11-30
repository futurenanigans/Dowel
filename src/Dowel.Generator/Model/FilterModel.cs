namespace Dowel.Generator.Model;

// One filter type that a generated filtered action takes: the conditions ApplyFilter applies and the sort ApplySort
// chooses from. A condition's Path is the property or dotted path on the entity, its ValueType the type a set value is
// read as (the Optional's T, the any-of list's element, or the range's T), and its ColumnType the column's own type,
// which an any-of list is copied into so Contains takes the column as it is. ColumnLacksEqualityOperator is set for a
// struct column that declares no ==, which an equality condition compares with Equals. A sort's ColumnType is the
// enum its SortOrder takes, and each key maps one enum member to the path it orders by. A path is written as the C#
// expression the generated code reads, with the null-forgiving operator after each navigation that can be null.
// PageMembers names the IPagedRequest members the filter type exposes under their own names; a member it implements
// explicitly is not among them and is read through the interface.

internal enum ConditionKind
{
    Equals,
    AnyOf,
    Range,
}

internal sealed record FilterModel(string FilterType, EquatableArray<FilterCondition> Conditions, FilterSort? Sort, EquatableArray<string> PageMembers);

internal sealed record FilterCondition(string Property, ConditionKind Kind, string Path, string ValueType, string ColumnType, bool ColumnLacksEqualityOperator);

internal sealed record FilterSort(string Property, string ColumnType, EquatableArray<SortKey> Keys);

internal sealed record SortKey(string Member, string Path);
