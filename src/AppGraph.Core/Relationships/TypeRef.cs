namespace AppGraph.Core.Relationships;

/// <summary>A type mentioned by a relationship.</summary>
/// <param name="TypeId">Inventory type ID of the generic definition when the type is defined in the solution; otherwise null.</param>
/// <param name="MetadataName">Generic-definition metadata name, e.g. <c>System.Collections.Generic.IReadOnlyList`1</c>.</param>
/// <param name="AssemblyName">Assembly the type was resolved from (reference assembly for framework types).</param>
/// <param name="Display">The type as used, with type arguments, e.g. <c>SampleShop.Data.IRepository&lt;SampleShop.Data.Entities.Product, int&gt;</c>.</param>
public sealed record TypeRef(string? TypeId, string MetadataName, string AssemblyName, string Display)
{
    public bool IsExternal => TypeId is null;
}
