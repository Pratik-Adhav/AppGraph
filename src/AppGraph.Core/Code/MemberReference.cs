namespace AppGraph.Core.Code;

/// <summary>A reference to another member: an implemented interface member or an overridden member.</summary>
/// <param name="MemberId">Inventory member ID when the target is defined in the solution; null for external members.</param>
/// <param name="DocumentationId">Documentation-comment ID of the target's original definition, e.g. <c>M:System.IDisposable.Dispose</c>.</param>
/// <param name="AssemblyName">Assembly the target was resolved from (reference assembly name for framework members).</param>
public sealed record MemberReference(string? MemberId, string DocumentationId, string AssemblyName)
{
    public bool IsExternal => MemberId is null;
}
