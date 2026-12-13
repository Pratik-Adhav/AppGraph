namespace AppGraph.Core.Code;

/// <summary>A property/indexer accessor.</summary>
/// <param name="IsInitOnly">Setter declared with <c>init</c> (always true for record positional properties of record classes).</param>
public sealed record AccessorInfo(DeclaredAccessibility Accessibility, bool IsInitOnly);
