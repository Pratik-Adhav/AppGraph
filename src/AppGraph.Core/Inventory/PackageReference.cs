namespace AppGraph.Core.Inventory;

/// <summary>A direct <c>&lt;PackageReference&gt;</c> declared by a project (not transitive, not implicit).</summary>
/// <param name="Version">
/// The requested version exactly as declared (may be a range such as <c>[1.0,2.0)</c>), resolved through
/// Central Package Management when enabled. Null when no version could be determined.
/// </param>
/// <param name="TargetFrameworks">The project's TFMs under which this reference applies.</param>
public sealed record PackageReference(string Name, string? Version, IReadOnlyList<string> TargetFrameworks);
