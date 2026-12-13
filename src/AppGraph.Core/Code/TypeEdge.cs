namespace AppGraph.Core.Code;

/// <summary>Inheritance/implementation between two types that are both defined in the solution.</summary>
/// <param name="ToTypeId">ID of the target's generic definition (e.g. <c>...|Data.IRepository`2</c>).</param>
/// <param name="TargetDisplay">The target as written, with type arguments, e.g. <c>SampleShop.Data.IRepository&lt;SampleShop.Data.Entities.Product, int&gt;</c>.</param>
/// <param name="TargetFrameworks">Source type's TFMs in which this relation holds.</param>
public sealed record TypeEdge(
    string FromTypeId,
    string ToTypeId,
    TypeRelationKind Kind,
    string TargetDisplay,
    IReadOnlyList<string> TargetFrameworks);
