using AppGraph.Core.Code;
using AppGraph.Core.Database;

namespace AppGraph.Core.Links;

/// <summary>EXECUTES: a C# member runs a stored procedure.</summary>
/// <param name="MemberId">Inventory member ID of the method (lambdas belong to their enclosing member).</param>
/// <param name="Locations">C# call sites.</param>
public sealed record ExecutesEdge(
    string MemberId,
    string ProcedureId,
    DataTechnology Technology,
    LinkVia Via,
    IReadOnlyList<SourceLocation> Locations,
    IReadOnlyList<string> TargetFrameworks);

public enum TableAccessKind
{
    Read,
    Write,
}

/// <summary>READS / WRITES: a C# member reads or writes a table/view.</summary>
/// <param name="Operation">For writes: INSERT/UPDATE/DELETE/MERGE; null for reads.</param>
/// <param name="Columns">Column IDs when determinable (inline SQL; EF ExecuteUpdate SetProperty); empty otherwise.</param>
public sealed record TableAccessEdge(
    string MemberId,
    string ObjectId,
    TableAccessKind Access,
    WriteOperation? Operation,
    IReadOnlyList<string> Columns,
    DataTechnology Technology,
    LinkVia Via,
    IReadOnlyList<SourceLocation> Locations,
    IReadOnlyList<string> TargetFrameworks);
