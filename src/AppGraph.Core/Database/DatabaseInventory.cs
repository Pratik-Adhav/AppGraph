using AppGraph.Core.Diagnostics;

namespace AppGraph.Core.Database;

/// <summary>
/// Output of Layer 3a: SQL Server metadata read from the system catalog views. Server-agnostic: IDs are
/// <c>schema.object</c>; server names, object_ids and dates (which change between deploys) are not recorded.
/// All lists are sorted ordinally by ID.
/// </summary>
/// <param name="DatabaseName">Database the metadata was read from.</param>
/// <param name="Schemas">User schemas (dbo and user-created; not sys, INFORMATION_SCHEMA, guest or fixed-role schemas).</param>
public sealed record DatabaseInventory(
    string DatabaseName,
    IReadOnlyList<string> Schemas,
    IReadOnlyList<DbTable> Tables,
    IReadOnlyList<DbForeignKey> ForeignKeys,
    IReadOnlyList<DbView> Views,
    IReadOnlyList<DbProcedure> Procedures,
    IReadOnlyList<DbFunction> Functions,
    IReadOnlyList<DbDependency> Dependencies,
    IReadOnlyList<AnalysisDiagnostic> Diagnostics);
