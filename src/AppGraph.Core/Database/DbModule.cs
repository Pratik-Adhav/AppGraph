namespace AppGraph.Core.Database;

/// <summary>A view.</summary>
/// <param name="Definition">sys.sql_modules.definition: the full CREATE text as submitted; null when encrypted or not visible.</param>
public sealed record DbView(
    string Id,
    string Schema,
    string Name,
    IReadOnlyList<DbColumn> Columns,
    string? Definition,
    bool IsSchemaBound);

/// <summary>A stored procedure.</summary>
public sealed record DbProcedure(
    string Id,
    string Schema,
    string Name,
    IReadOnlyList<DbParameter> Parameters,
    string? Definition);

public enum DbFunctionKind
{
    Scalar,
    InlineTableValued,
    MultiStatementTableValued,
    ClrScalar,
    ClrTableValued,
}

/// <summary>A user-defined function.</summary>
/// <param name="ReturnType">Scalar functions: the return type; table-valued: <c>TABLE</c>.</param>
/// <param name="Columns">Table-valued functions: the result columns.</param>
public sealed record DbFunction(
    string Id,
    string Schema,
    string Name,
    DbFunctionKind Kind,
    IReadOnlyList<DbParameter> Parameters,
    string ReturnType,
    IReadOnlyList<DbColumn> Columns,
    string? Definition);
