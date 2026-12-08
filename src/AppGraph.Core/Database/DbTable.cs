namespace AppGraph.Core.Database;

/// <param name="Id"><c>schema.name</c>, e.g. <c>dbo.Products</c>.</param>
public sealed record DbTable(
    string Id,
    string Schema,
    string Name,
    IReadOnlyList<DbColumn> Columns,
    DbKeyConstraint? PrimaryKey,
    IReadOnlyList<DbKeyConstraint> UniqueConstraints);
