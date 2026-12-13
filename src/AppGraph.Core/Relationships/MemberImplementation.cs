namespace AppGraph.Core.Relationships;

public enum MemberImplementationKind
{
    /// <summary>The implementation member implements the interface member (implicitly or explicitly).</summary>
    InterfaceImplementation,

    /// <summary>The implementation member overrides the base member.</summary>
    Override,
}

/// <summary>
/// Interface member → implementing member, and base member → override. Lets the query engine expand a CALLS edge to an
/// interface/virtual member into its possible runtime targets.
/// </summary>
/// <param name="BaseMemberId">Interface/base member ID when defined in the solution; null when external (e.g. IDisposable.Dispose).</param>
/// <param name="BaseDocumentationId">Documentation-comment ID of the interface/base member's original definition.</param>
public sealed record MemberImplementation(
    string? BaseMemberId,
    string BaseDocumentationId,
    string BaseAssembly,
    string ImplementationMemberId,
    MemberImplementationKind Kind);
