using AppGraph.Core.Database;
using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace AppGraph.DbAnalysis;

/// <summary>Name-resolution index over a <see cref="DatabaseInventory"/>, built once and reused for many SQL texts.</summary>
public sealed class SqlCatalog
{
    public SqlCatalog(DatabaseInventory database) => Inner = new SqlModuleAnalyzer.Catalog(database);

    internal SqlModuleAnalyzer.Catalog Inner { get; }

    public string DatabaseName => Inner.DatabaseName;

    /// <summary>
    /// Resolves a stored-procedure name as passed in CommandText (e.g. <c>dbo.usp_X</c>, <c>[dbo].[usp_X]</c>, <c>usp_X</c>).
    /// The name is parsed with ScriptDom's identifier parser, never split by hand.
    /// </summary>
    public ProcedureResolution ResolveProcedure(string commandText)
    {
        var parser = new TSql160Parser(initialQuotedIdentifiers: true);
        var name = parser.ParseSchemaObjectName(new StringReader(commandText.Trim()), out var errors);
        if (errors.Count > 0 || name is null)
            return new ProcedureResolution(null, commandText, ProcedureResolutionKind.Invalid, false);

        var written = string.Join('.', name.Identifiers.Select(i => i.Value));
        if (name.ServerIdentifier is not null
            || (name.DatabaseIdentifier is { } db && !string.Equals(db.Value, DatabaseName, StringComparison.OrdinalIgnoreCase)))
            return new ProcedureResolution(null, written, ProcedureResolutionKind.CrossDatabase, false);

        var baseName = name.BaseIdentifier.Value;
        if (name.SchemaIdentifier is { } schema)
        {
            if (string.Equals(schema.Value, "sys", StringComparison.OrdinalIgnoreCase))
                return new ProcedureResolution(null, written, ProcedureResolutionKind.SystemProcedure, false);
            return Found(Inner.Find(schema.Value, baseName), written, schemaAssumed: false);
        }

        if (baseName.StartsWith("sp_", StringComparison.OrdinalIgnoreCase) && Inner.Find("dbo", baseName) is null)
            return new ProcedureResolution(null, written, ProcedureResolutionKind.SystemProcedure, false);
        return Found(Inner.Find("dbo", baseName), written, schemaAssumed: true);
    }

    private static ProcedureResolution Found(SqlModuleAnalyzer.CatalogObject? found, string written, bool schemaAssumed)
        => found is { Kind: SqlModuleAnalyzer.ObjectKind.Procedure }
            ? new ProcedureResolution(found.Id, written, ProcedureResolutionKind.Procedure, schemaAssumed)
            : new ProcedureResolution(null, written, ProcedureResolutionKind.Unresolved, schemaAssumed);
}

public enum ProcedureResolutionKind
{
    Procedure,
    SystemProcedure,
    CrossDatabase,
    Unresolved,

    /// <summary>The text is not a valid (multi-part) object name.</summary>
    Invalid,
}

/// <param name="ProcedureId">Catalog procedure ID when <see cref="Kind"/> is Procedure.</param>
/// <param name="SchemaAssumed">The name had no schema and was resolved in dbo.</param>
public sealed record ProcedureResolution(string? ProcedureId, string Written, ProcedureResolutionKind Kind, bool SchemaAssumed);

/// <summary>Result of <see cref="SqlModuleAnalyzer.AnalyzeText"/> for one SQL text.</summary>
public sealed record SqlTextAnalysis(
    Analyzability Analyzability,
    IReadOnlyList<SqlReadEdge> Reads,
    IReadOnlyList<SqlWriteEdge> Writes,
    IReadOnlyList<SqlCallEdge> Calls,
    IReadOnlyList<SqlColumnAccess> ColumnAccesses,
    IReadOnlyList<Core.Diagnostics.AnalysisDiagnostic> Diagnostics);
