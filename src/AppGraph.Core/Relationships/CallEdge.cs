using AppGraph.Core.Code;

namespace AppGraph.Core.Relationships;

public enum CallKind
{
    /// <summary>Method invocation (instance, static, extension, local function).</summary>
    Invocation,

    /// <summary><c>new T(...)</c>: call to the bound constructor.</summary>
    ObjectCreation,

    /// <summary><c>: base(...)</c> / <c>: this(...)</c>, including a primary-constructor base call.</summary>
    ConstructorInitializer,

    /// <summary>Property/indexer read (get accessor).</summary>
    PropertyGet,

    /// <summary>Property/indexer write (set/init accessor), including object initializers. Compound assignment records both get and set.</summary>
    PropertySet,

    /// <summary>User-defined operator (<c>a + b</c> bound to <c>op_Addition</c>).</summary>
    Operator,

    /// <summary>User-defined conversion operator.</summary>
    Conversion,

    /// <summary>Method group converted to a delegate (<c>Select(Map)</c>): a reference, not a call; the method may be invoked later through the delegate.</summary>
    MethodReference,
}

public enum CallerKind
{
    /// <summary>The caller is a member node (method, constructor, property, local function). Calls inside lambdas belong to the enclosing member.</summary>
    Member,

    /// <summary>The call is in a field or property initializer; the caller is the containing type.</summary>
    TypeInitializer,
}

public enum CallTargetKind
{
    /// <summary>A member node in the code inventory.</summary>
    SolutionMember,

    /// <summary>A member of a solution type that the compiler synthesized (implicit constructor, record Equals/op_Equality/&lt;Clone&gt;$, ...): no member node exists.</summary>
    SynthesizedMember,

    /// <summary>A member defined outside the solution (framework, NuGet).</summary>
    External,
}

/// <summary>
/// CALLS: the member the compiler bound at this call site. Calls through an interface or a virtual member point at that
/// interface/virtual member; possible runtime targets come from <see cref="MemberImplementation"/> links, never guessed here.
/// </summary>
/// <param name="CallerId">Member ID (<see cref="CallerKind.Member"/>) or type ID (<see cref="CallerKind.TypeInitializer"/>).</param>
/// <param name="TargetMemberId">Member ID when <see cref="TargetKind"/> is SolutionMember; for SynthesizedMember the would-be ID (no node); null for External.</param>
/// <param name="TargetDocumentationId">Documentation-comment ID of the target's original (generic) definition; for local functions, their member ID.</param>
/// <param name="TargetTypeId">Containing type ID when the target is in the solution; otherwise null.</param>
/// <param name="TargetAssembly">Assembly that defines the target.</param>
/// <param name="ReceiverTypeId">
/// For instance calls: the solution type ID of the receiver expression's static type (e.g. <c>IProductRepository</c> for
/// <c>_products.GetByIdAsync(id)</c>); null for static calls or receivers of external types. Possible runtime targets of an
/// interface/virtual call are only the implementations whose type is a subtype of this receiver.
/// </param>
/// <param name="Locations">Every call site with this caller, target and kind.</param>
public sealed record CallEdge(
    string CallerId,
    CallerKind CallerKind,
    CallKind Kind,
    CallTargetKind TargetKind,
    string? TargetMemberId,
    string TargetDocumentationId,
    string? TargetTypeId,
    string TargetAssembly,
    string? ReceiverTypeId,
    IReadOnlyList<SourceLocation> Locations,
    IReadOnlyList<string> TargetFrameworks);
