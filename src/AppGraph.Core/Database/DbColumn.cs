namespace AppGraph.Core.Database;

/// <summary>A column of a table, view, or table-valued function.</summary>
/// <param name="Id"><c>{ObjectId}.{Name}</c>, e.g. <c>dbo.Products.Name</c>.</param>
/// <param name="Ordinal">1-based position (order of sys.columns.column_id).</param>
/// <param name="DataType">SQL type as it would be declared: <c>nvarchar(200)</c>, <c>decimal(18,2)</c>, <c>datetime2(7)</c>, <c>nvarchar(max)</c>; user-defined types as <c>schema.name</c>.</param>
/// <param name="Identity">Seed and increment when the column is an IDENTITY column.</param>
/// <param name="ComputedDefinition">Expression text of a computed column (as stored by SQL Server).</param>
/// <param name="DefaultDefinition">Default constraint expression text (as stored by SQL Server, e.g. <c>((0))</c>).</param>
/// <param name="DefaultConstraintName">Name of the default constraint, if any.</param>
public sealed record DbColumn(
    string Id,
    string Name,
    int Ordinal,
    string DataType,
    bool IsNullable,
    DbIdentity? Identity,
    string? ComputedDefinition,
    bool IsPersisted,
    string? DefaultDefinition,
    string? DefaultConstraintName);

public sealed record DbIdentity(long Seed, long Increment);
