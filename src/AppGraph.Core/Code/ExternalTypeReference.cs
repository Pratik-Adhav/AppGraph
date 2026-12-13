namespace AppGraph.Core.Code;

/// <summary>Inheritance/implementation of a type that is not defined in the solution (framework, NuGet, ...).</summary>
/// <param name="MetadataName">Target's generic-definition metadata name, e.g. <c>System.IEquatable`1</c>.</param>
/// <param name="AssemblyName">Assembly the compiler resolved the target from (reference assembly name, e.g. <c>System.Runtime</c>).</param>
/// <param name="TargetDisplay">The target as written, with type arguments.</param>
public sealed record ExternalTypeReference(
    string FromTypeId,
    TypeRelationKind Kind,
    string MetadataName,
    string AssemblyName,
    string TargetDisplay,
    IReadOnlyList<string> TargetFrameworks);
