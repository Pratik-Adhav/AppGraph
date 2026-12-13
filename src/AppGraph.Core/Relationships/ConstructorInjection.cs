namespace AppGraph.Core.Relationships;

/// <summary>One injected dependency: a constructor-injection parameter (see <see cref="TypeUsageKind.ConstructorInjection"/>).</summary>
public sealed record ConstructorInjection(
    string TypeId,
    string ConstructorId,
    string ParameterName,
    TypeRef ParameterType,
    IReadOnlyList<string> TargetFrameworks);
