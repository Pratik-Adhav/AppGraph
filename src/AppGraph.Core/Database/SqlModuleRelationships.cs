using AppGraph.Core.Diagnostics;

namespace AppGraph.Core.Database;

public enum SqlModuleKind
{
    View,
    Procedure,
    Function,
}

public enum Analyzability
{
    /// <summary>Parsed and every statement analyzed.</summary>
    Full,

    /// <summary>Parsed, but contains dynamic SQL whose contents were not analyzed (see SQL002 diagnostics).</summary>
    Partial,

    /// <summary>The definition could not be parsed (SQL001) or is unavailable (encrypted).</summary>
    None,
}

/// <param name="ModuleId">View/procedure/function ID.</param>
/// <param name="DynamicSqlLines">Lines (1-based, within the definition) that execute dynamic SQL.</param>
public sealed record SqlModule(string ModuleId, SqlModuleKind Kind, Analyzability Analyzability, IReadOnlyList<int> DynamicSqlLines);

public enum WriteOperation
{
    Insert,
    Update,
    Delete,
    Merge,
}

/// <summary>READS: the module reads rows of a table or view.</summary>
/// <param name="Lines">Lines (1-based, within the module definition) where the object is read.</param>
public sealed record SqlReadEdge(string ModuleId, string ObjectId, IReadOnlyList<int> Lines);

/// <summary>WRITES: the module modifies a table (or view) with one operation.</summary>
/// <param name="Columns">Written column IDs (empty for DELETE, which affects whole rows).</param>
public sealed record SqlWriteEdge(string ModuleId, string ObjectId, WriteOperation Operation, IReadOnlyList<string> Columns, IReadOnlyList<int> Lines);

public enum SqlCallTargetKind
{
    Procedure,
    Function,

    /// <summary>A system procedure (sys.*); its behaviour is not part of the graph.</summary>
    SystemProcedure,

    /// <summary>Three/four-part name: another database or a linked server.</summary>
    CrossDatabase,

    /// <summary>Not found in the catalog.</summary>
    Unresolved,
}

/// <summary>CALLS: EXEC of a procedure, or call of a user-defined function.</summary>
/// <param name="TargetId">Resolved procedure/function ID; null unless <see cref="TargetKind"/> is Procedure or Function.</param>
/// <param name="TargetName">The name as written.</param>
public sealed record SqlCallEdge(string ModuleId, string? TargetId, string TargetName, SqlCallTargetKind TargetKind, IReadOnlyList<int> Lines);

public enum ColumnAccessKind
{
    Read,
    Write,
}

/// <summary>Column-level access, for "which modules affect this column".</summary>
/// <param name="Operation">For writes: the operation; null for reads.</param>
public sealed record SqlColumnAccess(string ModuleId, string ColumnId, ColumnAccessKind Access, WriteOperation? Operation, IReadOnlyList<int> Lines);

public enum DependencyAgreement
{
    Agree,

    /// <summary>sys.sql_expression_dependencies lists it; the parser found no reference.</summary>
    CatalogOnly,

    /// <summary>The parser found a reference that the catalog does not list.</summary>
    ParserOnly,
}

/// <summary>One referenced object of one module, compared between the parser and sys.sql_expression_dependencies.</summary>
public sealed record DependencyComparison(string ModuleId, string ReferencedId, DependencyAgreement Agreement);

/// <summary>Output of Layer 3b. All lists are sorted ordinally.</summary>
public sealed record SqlRelationshipInventory(
    IReadOnlyList<SqlModule> Modules,
    IReadOnlyList<SqlReadEdge> Reads,
    IReadOnlyList<SqlWriteEdge> Writes,
    IReadOnlyList<SqlCallEdge> Calls,
    IReadOnlyList<SqlColumnAccess> ColumnAccesses,
    IReadOnlyList<DependencyComparison> DependencyCheck,
    IReadOnlyList<AnalysisDiagnostic> Diagnostics);
