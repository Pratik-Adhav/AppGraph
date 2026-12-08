namespace AppGraph.Core.Relationships;

public enum TypeRelationshipKind
{
    /// <summary>Class → base class, or interface → base interface.</summary>
    Inherits,

    /// <summary>Class/struct/record → implemented interface.</summary>
    Implements,
}

/// <summary>INHERITS / IMPLEMENTS between two solution types (derived from the Layer 2a type edges).</summary>
public sealed record TypeRelationship(
    string FromTypeId,
    string ToTypeId,
    TypeRelationshipKind Kind,
    string TargetDisplay,
    IReadOnlyList<string> TargetFrameworks);
