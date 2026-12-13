namespace AppGraph.Query;

public enum StepDirection
{
    /// <summary>The graph edge points from <see cref="PathStep.FromId"/> to <see cref="PathStep.ToId"/>.</summary>
    Forward,

    /// <summary>The graph edge points from <see cref="PathStep.ToId"/> to <see cref="PathStep.FromId"/> (walked backwards).</summary>
    Reverse,
}

/// <summary>Why a result is only <i>possibly</i> related, or how it was reached. Flags accumulate along a path.</summary>
[Flags]
public enum ResultFlags
{
    None = 0,

    /// <summary>Reached through an implementation/override of the member that is actually called (possible runtime target).</summary>
    ViaImplementation = 1,

    /// <summary>Reached because the start member implements/overrides a member that is called (caller through the interface).</summary>
    ViaInterface = 2,

    /// <summary>Reached through a DI registration (interface → bound implementation).</summary>
    ViaDiBinding = 4,

    /// <summary>Reached through a stored procedure the member executes.</summary>
    ViaProcedure = 8,

    /// <summary>Inherited from a base type or base interface.</summary>
    Inherited = 16,

    /// <summary>A table-level access whose columns are not known (e.g. DELETE, EF reads), counted for a column.</summary>
    TableLevel = 32,

    /// <summary>Indirect: through another procedure that this one calls, or that calls it.</summary>
    Indirect = 64,

    /// <summary>The containing type of an affected member (reported, not expanded further).</summary>
    Container = 128,

    /// <summary>Through a foreign key.</summary>
    ForeignKey = 256,

    /// <summary>Through an HTTP call from the frontend to a backend endpoint (CALLS_API).</summary>
    ViaHttp = 512,
}

/// <summary>One hop of an explanation path, in traversal order.</summary>
public sealed record PathStep(string FromId, string EdgeType, string ToId, StepDirection Direction, ResultFlags Flag);

/// <param name="Depth">Number of counted hops (dispatch and containment hops cost nothing).</param>
/// <param name="Path">Shortest explanation from the start node (deterministic: ordinal tie-breaks).</param>
/// <param name="Details">Every distinct way the node was reached, e.g. <c>WRITES Update</c>, <c>READS via dbo.usp_CreateOrder</c>.</param>
public sealed record QueryHit(
    string NodeId,
    string NodeType,
    string Label,
    int Depth,
    ResultFlags Flags,
    IReadOnlyList<PathStep> Path,
    IReadOnlyList<string> Details);

/// <summary>A cycle met during traversal, as node IDs starting at the ordinally smallest one and returning to it.</summary>
public sealed record QueryCycle(IReadOnlyList<string> NodeIds);

/// <param name="Truncated">The depth limit stopped the traversal before it was exhausted.</param>
public sealed record QueryResult(
    string Query,
    IReadOnlyList<string> Start,
    IReadOnlyList<QueryHit> Hits,
    IReadOnlyList<QueryCycle> Cycles,
    bool Truncated);

/// <summary>Impact analysis: the affected set grouped by node type.</summary>
/// <param name="Unanalyzable">
/// For database changes: modules whose SQL was only partly analyzed (dynamic SQL) or not at all. Whether they are affected is
/// unknown, so they are listed for manual review instead of being guessed in or out.
/// </param>
public sealed record ImpactResult(
    QueryResult Traversal,
    IReadOnlyList<(string NodeType, IReadOnlyList<QueryHit> Hits)> Groups,
    IReadOnlyList<string> Unanalyzable);

/// <summary>One data flow from an endpoint down to a table or view.</summary>
/// <param name="Access">e.g. <c>READS</c>, <c>WRITES Update</c>.</param>
public sealed record FlowPath(IReadOnlyList<PathStep> Steps, string TableId, string Access, ResultFlags Flags);

public sealed record FlowPathsResult(string EndpointId, IReadOnlyList<FlowPath> Paths, IReadOnlyList<QueryCycle> Cycles, bool Truncated);

/// <summary>From a screen (route), component or frontend method to a backend endpoint it calls.</summary>
/// <param name="Steps">Route -ROUTES_TO-> component -CONTAINS-> member -CALLS-> ... -CALLS_API-> endpoint.</param>
/// <param name="Confidence">The CALLS_API link's confidence (high / medium).</param>
public sealed record ScreenApiPath(IReadOnlyList<PathStep> Steps, string EndpointId, string Confidence);

/// <summary>Every backend endpoint a screen reaches (the shortest path to each), and from each endpoint its data paths.</summary>
public sealed record ScreenPathsResult(
    string StartId,
    IReadOnlyList<ScreenApiPath> ApiPaths,
    IReadOnlyList<FlowPathsResult> DataPaths,
    IReadOnlyList<QueryCycle> Cycles,
    bool Truncated);

public enum MatchKind
{
    Id,
    ExactName,
    CaseInsensitiveName,
    QualifiedSuffix,
    Prefix,
    Substring,
    Fuzzy,
}

public sealed record LookupCandidate(string NodeId, string NodeType, string Label, MatchKind Match);

/// <summary>Resolution of a user-supplied name: a unique match, or the best-ranked candidates when ambiguous / not found.</summary>
public sealed record LookupResult(string? NodeId, IReadOnlyList<LookupCandidate> Candidates)
{
    public bool IsUnique => NodeId is not null;
}
