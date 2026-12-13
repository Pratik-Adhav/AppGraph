namespace AppGraph.Core.Database;

/// <summary>A PRIMARY KEY or UNIQUE constraint.</summary>
/// <param name="Id">
/// <c>{schema}.{constraint name}</c> (constraint names are unique per schema). For system-named constraints, whose names
/// change on every deploy, a structural ID instead: <c>{table}:PK({columns})</c> / <c>{table}:UQ({columns})</c>.
/// </param>
/// <param name="Columns">Key columns in key order.</param>
public sealed record DbKeyConstraint(string Id, string Name, bool IsSystemNamed, bool IsClustered, IReadOnlyList<string> Columns);
