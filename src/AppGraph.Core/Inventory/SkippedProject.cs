namespace AppGraph.Core.Inventory;

/// <summary>A solution entry that was recognized but not analyzed.</summary>
/// <param name="Id">Same ID scheme as <see cref="InventoryProject.Id"/>.</param>
public sealed record SkippedProject(string Id, string Name, string FullPath, SkipReason Reason, string Detail);
