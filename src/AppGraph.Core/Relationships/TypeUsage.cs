using AppGraph.Core.Code;

namespace AppGraph.Core.Relationships;

/// <summary>
/// USES: type → type. Type arguments count (<c>Task&lt;Product&gt;</c> uses Task`1 and Product). Not recorded: special
/// types (primitives, string, object, void), Nullable&lt;T&gt; itself, type parameters, anonymous types, self-use, and
/// base types/interfaces themselves (those are INHERITS/IMPLEMENTS; their type arguments are USES as TypeArgument).
/// </summary>
/// <param name="Target">The used type. <see cref="TypeRef.Display"/> is its generic definition's display.</param>
/// <param name="Kinds">All ways the target is used, sorted.</param>
/// <param name="Locations">Where it is used (declaration or expression), sorted.</param>
public sealed record TypeUsage(
    string FromTypeId,
    TypeRef Target,
    IReadOnlyList<TypeUsageKind> Kinds,
    IReadOnlyList<SourceLocation> Locations,
    IReadOnlyList<string> TargetFrameworks)
{
    public bool IsConstructorInjection => Kinds.Contains(TypeUsageKind.ConstructorInjection);
}
