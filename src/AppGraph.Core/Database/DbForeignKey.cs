namespace AppGraph.Core.Database;

/// <summary>A foreign key. Column pairs are in constraint order.</summary>
/// <param name="Id"><c>{schema}.{name}</c>; for system-named keys a structural ID: <c>{from table}({columns})-&gt;{to table}({columns})</c>.</param>
/// <param name="OnDelete">NO_ACTION, CASCADE, SET_NULL, or SET_DEFAULT (sys.foreign_keys.delete_referential_action_desc).</param>
/// <param name="IsDisabled">The constraint is disabled (not enforced).</param>
/// <param name="IsNotTrusted">Existing rows were not validated (WITH NOCHECK); the optimizer does not trust it.</param>
public sealed record DbForeignKey(
    string Id,
    string Name,
    bool IsSystemNamed,
    string FromTableId,
    string ToTableId,
    IReadOnlyList<DbForeignKeyColumn> Columns,
    string OnDelete,
    string OnUpdate,
    bool IsDisabled,
    bool IsNotTrusted);

public sealed record DbForeignKeyColumn(string FromColumn, string ToColumn);
