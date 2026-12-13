namespace AppGraph.Core.Inventory;

/// <summary>A direct <c>&lt;ProjectReference&gt;</c> declared by a project.</summary>
/// <param name="ProjectId">ID of the referenced project (same ID scheme as <see cref="InventoryProject.Id"/>).</param>
/// <param name="TargetFrameworks">The referencing project's TFMs under which this reference applies.</param>
public sealed record ProjectReference(string ProjectId, IReadOnlyList<string> TargetFrameworks);
